using ProjectDashboard.Contracts;

namespace ProjectDashboard.Models;

public sealed class LoadableAssemblyRow
{
    public required string Name { get; init; }

    public required string DllPath { get; init; }

    public required string TypeName { get; init; }

    public required LoadKind Kind { get; init; }
}

public sealed class LoadAssembliesViewModel
{
    public IReadOnlyList<LoadableAssemblyRow> Assemblies { get; init; } = [];

    public string? StatusMessage { get; init; }

    public string? ErrorMessage { get; init; }
}
