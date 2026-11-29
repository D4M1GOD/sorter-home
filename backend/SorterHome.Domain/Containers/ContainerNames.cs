namespace SorterHome.Domain.Containers;

/// <summary>The automatic name of a new container.</summary>
public static class ContainerNames
{
    /// <summary>
    /// "Container N", where N is the lowest positive number that no name of the room uses. Names
    /// are compared ignoring upper and lower case (ordinal, the same in every culture): "container 1"
    /// uses 1. Nothing else is ignored: "Container 01" or "Container  1" (two spaces) do not use 1.
    /// </summary>
    public static string Next(IEnumerable<string> usedNames)
    {
        var used = new HashSet<string>(usedNames, StringComparer.OrdinalIgnoreCase);
        var n = 1;
        while (used.Contains(NameFor(n)))
        {
            n++;
        }

        return NameFor(n);
    }

    private static string NameFor(int n) => $"Container {n}";
}
