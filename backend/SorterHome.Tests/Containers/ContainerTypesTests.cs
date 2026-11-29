using SorterHome.Domain.Containers;

namespace SorterHome.Tests.Containers;

/// <summary>The container types of the Domain, which must match the frontend's CONTAINER_TYPES.</summary>
public sealed class ContainerTypesTests
{
    [Fact]
    public void The_tough_box_is_rounded_from_inches_like_the_frontend()
    {
        // The frontend uses Math.round(inches × 25.4); none of these values ends in .5.
        static int InchesToMm(double inches) => (int)Math.Round(inches * 25.4, MidpointRounding.AwayFromZero);

        var type = ContainerTypes.ToughBox27Gal;

        Assert.Equal("tough-box-27-gal", type.Id);
        Assert.Equal((InchesToMm(30.5), InchesToMm(20.5)), (type.WidthMm, type.DepthMm));
        Assert.Equal((775, 521), (type.WidthMm, type.DepthMm));
    }

    [Fact]
    public void Find_returns_a_known_type()
    {
        Assert.Same(ContainerTypes.ToughBox27Gal, ContainerTypes.Find("tough-box-27-gal"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Tough-Box-27-Gal")]
    [InlineData(" tough-box-27-gal")]
    [InlineData("crate")]
    public void Find_compares_the_id_exactly(string? id)
    {
        Assert.Null(ContainerTypes.Find(id));
    }

    [Fact]
    public void A_rotation_of_90_swaps_the_width_and_the_depth()
    {
        var type = ContainerTypes.ToughBox27Gal;

        Assert.Equal(new Footprint(775, 521), type.FootprintFor(0));
        Assert.Equal(new Footprint(521, 775), type.FootprintFor(90));
    }
}
