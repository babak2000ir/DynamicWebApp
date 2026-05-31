namespace ClassLibrary2;

using ProjectDashboard.Contracts;

public class Class1 : IDynamicLoadableClassLibrary
{
	public static LoadKind Type() => LoadKind.Dynamic;

	public void EntryPoint()
	{
		Console.WriteLine(Main());
	}

	public string Main()
	{
		var assemblyName = typeof(Class1).Assembly.GetName().Name ?? nameof(Class1);
		return $"I'm \"{assemblyName}\"";
	}
}
