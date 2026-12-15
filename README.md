# Co-op Reward Trading

A mod for Slay the Spire 2. [Get it on the Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3820047488).

Your partner got the relic that fits your deck, and you got the one that fits theirs. Now you can swap.

## How it works

When you've picked something up in a room where trading is allowed, a **Trade** button appears just above Proceed. It lets you offer one of those things to another player, and it goes away once there's nothing left to trade or you move on (it can stay up over the map, but never into the next fight). Only things from this room count: once you move on, what you got earlier can't be traded any more. They get a request and can give you something of their own in return, or decline. Nothing moves unless they accept.

Trades are like for like: a card for a card, a relic for a relic, a potion for a potion.

You can trade after a fight, in a shop, and in a question mark room that gives you a reward. Treasure rooms are left out, since those are meant to be talked over together, and so are the Ancients.

## Good to know

- You trade things you've already picked up, so a relic you give away has already done whatever it does when picked up.
- Cards from another character can be traded and may not work in your deck (orbs, stars and so on). There's no warning for that yet.
- Not during a fight. An offer has no time limit, and moving to another room clears it.
- We've made dozens of trades with it in our own two-player runs. If something does go wrong, please leave a comment.
- The mod's own text is in English or Simplified Chinese, following the game's language setting (Traditional Chinese too).

## Settings

You can change these with [SSMM (Slay the Spire Mod Menu)](https://steamcommunity.com/sharedfiles/filedetails/?id=3852639375). Without it, the mod works as described above.

- Trade anything you have, at any time outside a fight, instead of only what you got in the room you're in. The other player needs this on too to give you something older back.
- Hide the Trade button, or move it if it covers something. You can also start a trade from SSMM's Control Panel.
- Choose what you trade (cards, relics, potions) and where (after fights, in shops, in question mark rooms). Other offers are turned down for you.
- Turn down every offer, or only the ones you have nothing to give back for.
- Skip the message that your offer was sent.

Everyone chooses these for themselves.

**Co-op:** this mod changes gameplay, so everyone in the lobby needs the same version of it or the game won't let them join. Here it also does a real job: it's what keeps everyone's game in sync.

![](docs/image.png)

![](docs/01-ssmm-trade-request.png)

![](docs/02-ssmm-ssmm-sts2trade.png)

## Building

You need the .NET 9 SDK. Run `dotnet build -c Release`. It uses your installed copy of the game if it finds one, and public reference assemblies if it doesn't. The mod is `bin/Release/net9.0/Sts2Trade.dll` plus `Sts2Trade.json`.

Built for game version 0.111.1. Some code comments mention `docs/`, `research/` and `tools/` files from my own workspace. They aren't in this repo and you don't need them to build.

## License

The code in this repo is under the [MIT license](LICENSE). This is an unofficial fan mod. Slay the Spire 2 belongs to Mega Crit, and none of the game's files are included.

## 简体中文

多人游戏中，与队友交换你在当前房间获得的卡牌、遗物和药水。只能同类交换：卡牌换卡牌，遗物换遗物，药水换药水。

在可以交易的房间里获得了东西后，“前进”按钮正上方会出现“交易”按钮。对方可以拿出自己的东西交换，也可以拒绝；对方接受之前，不会有任何东西转移。可以在战斗结束后、商店里，以及给予奖励的未知房间中交易；宝箱房间和先古之民除外，战斗中也不能交易。遇到问题请留言。

安装 [SSMM（Slay the Spire Mod Menu）](https://steamcommunity.com/sharedfiles/filedetails/?id=3852639375)后可以调整设置：战斗之外随时交易你拥有的任何东西、隐藏或移动交易按钮、交易哪些东西、在哪里交易，以及自动拒绝哪些请求。每位玩家的设置只影响自己。不安装 SSMM 也可以正常使用本模组。

多人游戏中，所有玩家都需要安装相同版本的本模组，否则无法加入。

本模组的界面文字支持简体中文和繁體中文，跟随游戏的语言设置。
