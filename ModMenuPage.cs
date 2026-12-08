using System.ComponentModel;
using Sts2Loc;

namespace Sts2Trade;

/// <summary>
/// Co-op Reward Trading in SSMM. Both settings only affect this player.
/// SSMM (Slay the Spire Mod Menu) finds this class by its name, so nothing here needs it: public
/// properties are settings, and methods with a DisplayName are buttons in its Control Panel.
/// Without SSMM, the settings keep the values below.
/// </summary>
internal static class ModMenuPage
{
    [DisplayName("Show the Trade button")]
    [Description("You can still answer offers from other players when it's hidden.")]
    public static bool ShowTradeButton { get; set; } = true;

    [DisplayName("Turn down every offer")]
    [Description("Offers are declined for you, without asking.")]
    public static bool DeclineOffers { get; set; } = false;

    internal static string Translate(string english) => L.T(english);
}
