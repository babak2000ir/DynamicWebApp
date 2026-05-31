namespace ProjectDashboard.Contracts;

public interface ILoadableClassLibrary
{
    public static abstract LoadKind Type();
}

public interface IStaticLoadableClassLibrary : ILoadableClassLibrary
{
    public static abstract void EntryPoint();
}

public interface IDynamicLoadableClassLibrary : ILoadableClassLibrary
{
    public void EntryPoint();
}