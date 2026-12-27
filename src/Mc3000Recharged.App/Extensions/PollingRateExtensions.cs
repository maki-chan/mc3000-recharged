using Mc3000Recharged.App.Enums;
using Mc3000Recharged.Core.Enums;

namespace Mc3000Recharged.App.Extensions;

internal static class PollingRateExtensions
{
    extension(PollingRate rate)
    {
        #region Properties

        internal TextKey Text => rate switch
        {
            PollingRate.HighResolution => TextKey.PollingRateHigh,
            PollingRate.HighestResolution => TextKey.PollingRateHighest,
            _ => TextKey.PollingRateStandard,
        };

        #endregion
    }
}
