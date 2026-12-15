namespace Sts2Loc;

/// <summary>Simplified Chinese (zhs) text for Sts2Trade. Keys are the exact English passed to L.T / L.F.</summary>
internal static partial class L
{
    private static readonly Dictionary<string, string> Zhs = new()
    {
        // The Trade button
        ["Trade"] = "交易",
        ["Trade ({0})"] = "交易（{0}）",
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
        ["Trade With"] = "选择交易对象",
        ["Choose a player. They will be asked to put up something of the same kind in return."] =
            "选择一名玩家。对方需要拿出同类物品作为交换。",
        ["Offer to {0}"] = "向{0}提出交易",
        ["Pick one of the things you picked up in this room. Cards trade for cards, relics for relics, potions for potions."] =
            "从你在这个房间获得的东西中选一件。卡牌换卡牌，遗物换遗物，药水换药水。",
        ["Card: {0}"] = "卡牌：{0}",
        ["Relic: {0}"] = "遗物：{0}",
        ["Potion: {0}"] = "药水：{0}",
        ["Ok"] = "确定",
        ["Cancel"] = "取消",

        // Waiting on the answer
        ["Offer Sent"] = "交易请求已发送",
        ["Waiting for {0} to put something up in return."] = "等待{0}拿出东西作为交换……",
        ["Trade Declined"] = "交易被拒绝",
        ["They turned the offer down."] = "对方拒绝了你的交易请求。",

        // The other player's screen
        ["Trade Request"] = "交易请求",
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
        ["Give {0}"] = "交出{0}",
        ["Decline"] = "拒绝",

        // SSMM: settings and Control Panel
        ["Show the Trade button"] =
            "显示交易按钮",
        ["When it's hidden, you can still answer offers, and start a trade from the Control Panel."] =
            "隐藏后，你仍然可以回应交易请求，也可以从控制面板发起交易。",
        ["Trade button"] = "交易按钮",
        ["Move the button left"] = "向左移动按钮",
        ["For when it covers something. 0 is just above Proceed."] =
            "如果按钮挡住了其他东西，可以移动它。0 表示在“前进”按钮正上方。",
        ["Trade one of the {0} things you picked up in this room with another player"] =
            "从你在这个房间获得的{0}样东西里选一样，与其他玩家交易",
        ["Move the button up"] = "向上移动按钮",
        ["What you trade (offers of the rest are turned down)"] = "交易哪些东西（其余的请求会自动拒绝）",
        ["Cards"] = "卡牌",
        ["Relics"] = "遗物",
        ["Potions"] = "药水",
        ["Where you trade (elsewhere, offers are turned down)"] = "在哪里交易（在其他地方会自动拒绝请求）",
        ["After fights"] = "战斗结束后",
        ["In shops"] = "商店里",
        ["In question mark rooms"] = "？房间中",
        ["Offers"] = "交易请求",
        ["Turn down every offer"] =
            "拒绝所有交易请求",
        ["Offers are declined for you, without asking."] =
            "自动拒绝交易请求，不再询问。",
        ["Turn down offers you can't match"] = "拒绝无法交换的请求",
        ["Only asks you when you have something of the same kind from this room to give back."] =
            "只有当你在这个房间获得了可用来交换的同类物品时，才会询问你。",
        ["Say when your offer is sent"] = "发送交易请求后提示",
        ["You're always told when an offer is turned down."] = "交易请求被拒绝时，始终会通知你。",
        ["Start a trade"] = "发起交易",
        ["The same as the Trade button."] = "与交易按钮的作用相同。",
        ["Close this menu to choose a player."] = "关闭此菜单，然后选择一名玩家。",
        ["Your settings for this mod leave out what you got in this room."] =
            "按照你对本模组的设置，你在这个房间获得的东西不参与交易。",
        // Anything, anywhere
        ["Anything you have, anywhere"] = "交易任何东西，在任何地方",
        ["Not only what you got in this room: everything you hold, at any time outside a fight. The other player needs this on too to give you something older back."] =
            "不只是在这个房间获得的东西：战斗之外随时可以交易你拥有的一切。对方也需要开启此项，才能用较早获得的东西和你交换。",
        ["Not used while you trade anything, anywhere."] = "开启“交易任何东西，在任何地方”时不使用此项。",
        ["Trade something you have with another player"] = "与另一名玩家交易你拥有的东西",
        ["Pick one of the things you have. Cards trade for cards, relics for relics, potions for potions."] =
            "从你拥有的东西中选一件。卡牌换卡牌，遗物换遗物，药水换药水。",
        ["You have nothing of the same kind to trade back, so this one cannot go ahead."] =
            "你没有可用来交换的同类物品，因此无法进行这次交易。",
    };
}
