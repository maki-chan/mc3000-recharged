using Mc3000Recharged.Core.Exceptions;

namespace Mc3000Recharged.App.Exceptions;

/// <summary>
/// The settings of a slot are no longer those that the user has seen, for example because someone changed them at the charger.
/// Nothing was written.
/// </summary>
internal sealed class SettingsChangedException() : ChargerException("The settings were changed in the meantime.");
