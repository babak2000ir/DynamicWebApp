using System.Diagnostics;
using System.Reflection;
using System.Runtime.Loader;
using Microsoft.AspNetCore.Mvc;
using ProjectDashboard.Contracts;
using ProjectDashboard.Models;

namespace ProjectDashboard.Controllers;

public class HomeController : Controller
{
    private const string BaseLoadableInterfaceName = "ProjectDashboard.Contracts.ILoadableClassLibrary";
    private const string StaticLoadableInterfaceName = "ProjectDashboard.Contracts.IStaticLoadableClassLibrary";
    private const string DynamicLoadableInterfaceName = "ProjectDashboard.Contracts.IDynamicLoadableClassLibrary";
    private static readonly object ConsoleCaptureLock = new();

    private readonly IWebHostEnvironment _environment;

    public HomeController(IWebHostEnvironment environment)
    {
        _environment = environment;
    }

    public IActionResult Index()
    {
        return View();
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [HttpGet]
    public IActionResult LoadAssemblies(string? statusMessage = null, string? errorMessage = null)
    {
        var model = new LoadAssembliesViewModel
        {
            Assemblies = DiscoverLoadableAssemblies(),
            StatusMessage = statusMessage,
            ErrorMessage = errorMessage
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult RunEntryPoint(string dllPath, string typeName)
    {
        try
        {
            var output = ExecuteEntryPoint(dllPath, typeName);
            var statusMessage = $"EntryPoint() executed for: {typeName}.";
            if (!string.IsNullOrWhiteSpace(output))
            {
                statusMessage += $"{Environment.NewLine}Console output: {output}";
            }

            return RedirectToAction(nameof(LoadAssemblies), new
            {
                statusMessage
            });
        }
        catch (Exception ex)
        {
            return RedirectToAction(nameof(LoadAssemblies), new
            {
                errorMessage = ex.Message
            });
        }
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }

    private IReadOnlyList<LoadableAssemblyRow> DiscoverLoadableAssemblies()
    {
        var probingRoot = Directory.GetParent(_environment.ContentRootPath)?.FullName ?? _environment.ContentRootPath;
        var rows = new List<LoadableAssemblyRow>();

        foreach (var dllPath in Directory.EnumerateFiles(probingRoot, "*.dll", SearchOption.AllDirectories))
        {
            if (!TryLoadAssembly(dllPath, out var assembly))
            {
                continue;
            }

            foreach (var type in GetLoadableTypes(assembly))
            {
                var kind = ResolveLoadKind(type);
                if (kind is null)
                {
                    continue;
                }

                rows.Add(new LoadableAssemblyRow
                {
                    Name = assembly.GetName().Name ?? Path.GetFileNameWithoutExtension(dllPath),
                    DllPath = dllPath,
                    TypeName = type.FullName ?? type.Name,
                    Kind = kind.Value
                });
            }
        }

        return rows
            .OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(r => r.DllPath, StringComparer.OrdinalIgnoreCase)
            .ThenBy(r => r.TypeName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static bool TryLoadAssembly(string dllPath, out Assembly assembly)
    {
        try
        {
            assembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(dllPath));
            return true;
        }
        catch
        {
            assembly = null!;
            return false;
        }
    }

    private static IEnumerable<Type> GetLoadableTypes(Assembly assembly)
    {
        Type[] types;
        try
        {
            types = assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            types = ex.Types.Where(t => t is not null).Cast<Type>().ToArray();
        }

        return types.Where(t => !t.IsAbstract && !t.IsInterface && ImplementsLoadableInterface(t));
    }

    private static bool ImplementsLoadableInterface(Type type)
    {
        return type.GetInterfaces().Any(i =>
            string.Equals(i.FullName, BaseLoadableInterfaceName, StringComparison.Ordinal));
    }

    private static LoadKind? ResolveLoadKind(Type type)
    {
        if (ImplementsInterface(type, StaticLoadableInterfaceName))
        {
            return LoadKind.Static;
        }

        if (ImplementsInterface(type, DynamicLoadableInterfaceName))
        {
            return LoadKind.Dynamic;
        }

        return null;
    }

    private static bool ImplementsInterface(Type type, string interfaceFullName)
    {
        return type.GetInterfaces().Any(i =>
            string.Equals(i.FullName, interfaceFullName, StringComparison.Ordinal));
    }

    private static string ExecuteEntryPoint(string dllPath, string typeName)
    {
        if (!TryLoadAssembly(dllPath, out var assembly))
        {
            throw new InvalidOperationException($"Unable to load assembly from path: {dllPath}");
        }

        var targetType = assembly.GetType(typeName, throwOnError: false, ignoreCase: false);
        if (targetType is null)
        {
            throw new InvalidOperationException($"Type not found: {typeName}");
        }

        var kind = ResolveLoadKind(targetType);
        if (kind is null)
        {
            throw new InvalidOperationException($"Type does not implement a supported loadable interface: {typeName}");
        }

        if (kind == LoadKind.Static)
        {
            var staticEntryPoint = targetType.GetMethod("EntryPoint", BindingFlags.Public | BindingFlags.Static);
            if (staticEntryPoint is null)
            {
                throw new MissingMethodException(typeName, "EntryPoint");
            }

            return CaptureConsoleOutput(() => staticEntryPoint.Invoke(null, null));
        }

        var instanceEntryPoint = targetType.GetMethod("EntryPoint", BindingFlags.Public | BindingFlags.Instance);
        if (instanceEntryPoint is null)
        {
            throw new MissingMethodException(typeName, "EntryPoint");
        }

        var instance = Activator.CreateInstance(targetType)
            ?? throw new InvalidOperationException($"Unable to create instance of {typeName}.");
        return CaptureConsoleOutput(() => instanceEntryPoint.Invoke(instance, null));
    }

    private static string CaptureConsoleOutput(Action action)
    {
        lock (ConsoleCaptureLock)
        {
            var originalOut = Console.Out;
            using var writer = new StringWriter();

            try
            {
                Console.SetOut(writer);
                action();
                writer.Flush();
                return writer.ToString().TrimEnd();
            }
            finally
            {
                Console.SetOut(originalOut);
            }
        }
    }
}
