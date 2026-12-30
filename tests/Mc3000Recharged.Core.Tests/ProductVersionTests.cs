using System.Diagnostics;

namespace Mc3000Recharged.Core.Tests;

public sealed class ProductVersionTests
{
    #region Public Methods

    [Fact]
    public void Current_ComparedWithTheBuiltFile_IsTheSameWithoutTheCommit()
    {
        var file = FileVersionInfo.GetVersionInfo(typeof(ProductVersion).Assembly.Location);

        var version = ProductVersion.Current;

        version.Should().MatchRegex("^[0-9]");
        version.Should().Be(file.ProductVersion?.Split('+')[0]);
    }

    #endregion
}
