using SorterHome.Domain.Containers;

namespace SorterHome.Tests.Containers;

/// <summary>The automatic name of a new container, in the Domain alone.</summary>
public sealed class ContainerNamesTests
{
    [Fact]
    public void Starts_at_1()
    {
        Assert.Equal("Container 1", ContainerNames.Next([]));
    }

    [Fact]
    public void Takes_the_lowest_free_number()
    {
        Assert.Equal("Container 2", ContainerNames.Next(["Container 1", "Container 3"]));
        Assert.Equal("Container 4", ContainerNames.Next(["Container 3", "Container 1", "Container 2"]));
    }

    [Fact]
    public void Ignores_upper_and_lower_case()
    {
        Assert.Equal("Container 3", ContainerNames.Next(["container 1", "CONTAINER 2"]));
    }

    [Theory]
    [InlineData("Container 01")]
    [InlineData("Container  1")]
    [InlineData("Container 1a")]
    [InlineData("Container1")]
    [InlineData("Box 1")]
    [InlineData("Tools")]
    public void Only_an_exact_name_uses_a_number(string name)
    {
        Assert.Equal("Container 1", ContainerNames.Next([name]));
    }
}
