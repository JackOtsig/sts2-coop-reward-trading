namespace Sts2Loc;

/// <summary>Simplified Chinese (zhs) text for Sts2Trade. Keys are the exact English passed to L.T / L.F.</summary>
internal static partial class L
{
    private static readonly Dictionary<string, string> Zhs = new()
    {
        // The Trade button
        ["TRADE"] = "交易",
        ["TRADE ({0})"] = "交易（{0}）",
        ["Trade something you picked up in this room with another player"] = "与另一名玩家交易你在这个房间获得的东西",

        // Why a trade can't start
        ["Trading needs another player in the run."] = "本局中需要有另一名玩家才能交易。",
        ["You can't trade during a fight. Finish it first."] = "战斗中无法交易。请先结束战斗。",
        ["You can't trade here. You can trade after a fight, in a shop, and in a question mark room, but not in a treasure room or at an Ancient."] =
            "这里无法交易。战斗结束后、商店里和？房间中可以交易，宝箱房和先古之民处则不行。",
        ["You have not picked anything up in this room yet. You can only trade things you got here."] =
            "你还没有在这个房间获得任何东西。只能交易在这里获得的东西。",
        ["There is nobody else in this run."] = "本局中没有其他玩家。",

        // Picking a partner and an item
        ["Player {0}"] = "玩家{0}",
        ["TRADE WITH"] = "选择交易对象",
        ["Choose a player. They will be asked to put up something of the same kind in return."] =
            "选择一名玩家。对方需要拿出同类物品作为交换。",
        ["OFFER TO {0}"] = "向{0}提出交易",
        ["Pick one of the things you picked up in this room. Cards trade for cards, relics for relics, potions for potions."] =
            "从你在这个房间获得的东西中选一件。卡牌换卡牌，遗物换遗物，药水换药水。",
        ["Card: {0}"] = "卡牌：{0}",
        ["Relic: {0}"] = "遗物：{0}",
        ["Potion: {0}"] = "药水：{0}",
        ["OK"] = "确定",
        ["CANCEL"] = "取消",

        // Waiting on the answer
        ["OFFER SENT"] = "交易请求已发送",
        ["Waiting for {0} to put something up in return."] = "等待{0}拿出东西作为交换……",
        ["TRADE DECLINED"] = "交易被拒绝",
        ["They turned the offer down."] = "对方拒绝了你的交易请求。",

        // The other player's screen
        ["TRADE REQUEST"] = "交易请求",
        ["{0} offers you a card: {1}."] = "{0}想和你交易一张卡牌：{1}。",
        ["{0} offers you a relic: {1}."] = "{0}想和你交易一件遗物：{1}。",
        ["{0} offers you a potion: {1}."] = "{0}想和你交易一瓶药水：{1}。",
        ["Choose one of yours to give back."] = "选择你的一件同类物品作为交换。",
        ["You have no card from this room to trade back, so this one cannot go ahead."] =
            "你在这个房间没有获得可用来交换的卡牌，因此无法进行这次交易。",
        ["You have no relic from this room to trade back, so this one cannot go ahead."] =
            "你在这个房间没有获得可用来交换的遗物，因此无法进行这次交易。",
        ["You have no potion from this room to trade back, so this one cannot go ahead."] =
            "你在这个房间没有获得可用来交换的药水，因此无法进行这次交易。",
        ["GIVE {0}"] = "交出{0}",
        ["DECLINE"] = "拒绝",

        // SSMM: settings and Control Panel
        ["Show the Trade button"] =
            "显示交易按钮",
        ["You can still answer offers from other players when it's hidden."] =
            "隐藏后，你仍然可以回应其他玩家的交易请求。",
        ["Turn down every offer"] =
            "拒绝所有交易请求",
        ["Offers are declined for you, without asking."] =
            "自动拒绝交易请求，不再询问。",
    };
}
