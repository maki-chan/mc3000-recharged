using Mc3000Recharged.Core.Extensions;

namespace Mc3000Recharged.Core.Tests;

public sealed class SpanExtensionsTests
{
    #region Public Methods

    [Theory]
    [InlineData(0, 0x00, 0x00)]
    [InlineData(65535, 0xFF, 0xFF)]
    public void WriteUInt16_ValueAtLimit_IsWritten(int value, byte high, byte low)
    {
        var data = new byte[2];

        data.WriteUInt16(0, value);

        data.Should().Equal(high, low);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(65536)]
    public void WriteUInt16_ValueOutsideLimits_ThrowsOverflowException(int value)
    {
        var act = () => new byte[2].WriteUInt16(0, value);

        act.Should().ThrowExactly<OverflowException>();
    }

    #endregion
}
