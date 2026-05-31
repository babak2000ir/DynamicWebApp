namespace ClassLibrary1;

using ProjectDashboard.Contracts;

public class Class1 : IStaticLoadableClassLibrary
{
	public static LoadKind Type() => LoadKind.Static;

	public static void EntryPoint()
	{
		Console.WriteLine(Main());
	}

	public static string Main()
	{
		var assemblyName = typeof(Class1).Assembly.GetName().Name ?? nameof(Class1);
		return $"I'm \"{assemblyName}\"";
	}
}
