# Changelog

## 0.9.3

- Putting back the furniture the house came with (the repair for older saves, and UninstallPrep) now goes by the house you live in. It works at the lighthouse too, and when another mod puts a survivor in someone else's home.
- Package Bank does less work in the background while you're at home.

## 0.9.1

- Now in Spanish too. This is a machine translation. For Spanish you need Exiled's Toolkit 0.53.1 or later.

## 0.9.0

- The bank window has a new look that matches Cooking Hub, Crafting Hub and Storage Hub. The shelves are on the left, your yard and the bank are side by side in the middle, and the package you click is on the right.
- Click a package to see what it does, its refund, the build spot it goes on, its power use, its storage slots, and its color and appearance.
- Search for a package by name, in your yard and in the bank at once.
- Bank all and Take out all move every package the list shows. Pick a shelf or search first to move only those.
- Packages that are the same share one row with a count.
- Each shelf also shows how many packages in your yard belong on it.
- Needs Exiled's Toolkit 0.51.0 or newer.
- Made for Survival Log 1.3.25706.

## 0.8.10

- Now in Korean, Japanese, Russian and French too. These are machine translations. They need Exiled's Toolkit 0.47.0 or later.
- Made for Survival Log 1.2.24806.

## 0.8.9

- Made for Survival Log 1.2.24510. Needs Exiled's Toolkit 0.38.0 or newer.
- The Pack up tooltip on a story piece that also has a reason (like "Turn it off first") now shows the reason and the story warning as two parts with a line between them, the way the game's tooltips do. Before, the two ran together on one line.

## 0.8.8

- Made for Survival Log 1.2.24510. Needs Exiled's Toolkit 0.38.0 or newer.
- Cleaned up how the mod keeps its text, so it can be translated. Nothing you see changes.

## 0.8.7

- Made for Survival Log 1.2.24510. Needs Exiled's Toolkit 0.34.0 or newer.
- Cleaned up how the mod keeps its text, so it can be translated. Nothing you see changes.

## 0.8.6

- Made for Survival Log 1.2.24330.
- Fixed: the extra-large poultry coop and beast cage couldn't go in the bank. They go on the large shelf now.
- Pack up now refuses a coop, cage, rat box or fish pond that still has animals, eggs or upgrades in it, since the game throws those away. It also refuses your dog's only doghouse, since losing it costs the dog Mood and Intimacy. The click menu entry says why.
- Pack up now moves a coop or cage's manure into your inventory as Basic Fertilizer first, the same as its Clean All button. Before, the manure was thrown away. If your inventory runs out of room, the piece stays put and a message says to make room.
- A packed-up piece now keeps its appearance, such as a Christmas one. It stays with the package in the yard and in the bank, and the piece gets it back when you install it.

## 0.8.5

- Made for Survival Log 1.2.24311.

## 0.8.4

- Small speed up: the mod reads the time and the frame in a cheaper way.
- Made for Survival Log 1.1.21671.

## 0.8.3

- Fixed: Pack up failed on some house furniture, like the office clutter, the printer, the pallet jack and the wooden crate in the Warehouse Manager's home. The game has no package for these pieces, so the mod now gives each one a wooden box of its size, and Pack up works on them.
- Furniture with no shop price is refunded at what the pawn shop pays for it.
- `UninstallPrep` now also puts these pieces back where they stood when they're in a yard package or the bank, since without the mod their packages are invisible. The log lists any it can't put back, for you to place yourself.
- When Pack up or Take out can't finish, the log now says why.

## 0.8.2

- The spots where house furniture stood no longer check anything on a timer. They update only when you load a save, come home from a trip, pack up or remove furniture, or change a setting.

## 0.8.1

- Changed: `SpotsWhereFixturesStood` is now off by default, so updating changes nothing until you turn it on.
- Fixed: a spot that opened while the Layout screen was open showed on every floor until you opened the screen again. It now shows only on its own floor, like the other spots.
- A new spot's box is always copied from a spot of the same size, so it is never too big or too small to click.
- The spots are checked less often while nothing changes at home.
- Works with Survival Log 1.1.20719 and 1.1.21271.

## 0.8.0

- Fixed: some of the house furniture (cabinets, workbenches, the radio and more) doesn't stand on a build spot. Once you packed one up or removed it, nothing could go where it stood again, not even that piece. Now a build spot of its size opens there, so its package or anything else that size can go back. Turn it on with the setting `SpotsWhereFixturesStood`.
- New setting `UninstallPrep` under Uninstall, off by default. Turn it on before you remove the mod: it packs up every piece standing on one of those spots, since the game without the mod has no spot there. The README's Uninstall section has the steps.
- Works with Survival Log 1.1.20719 and 1.1.21271.

## 0.7.3

- Clearer wording on screen and on the Mods screen.
- Made for Survival Log 1.1.20719.

## 0.7.2

- New setting `PackUp`, on by default. Set it to false to take Pack up out of the click menu on placed furniture. The change applies right away.
- Made for Survival Log 1.1.20719.

## 0.7.1

- Fixed: Pack up no longer shows on the basement entrance, or on anything else the Layout screen can't remove. A packed-up basement entrance could not be put back.
- Fixed: Pack up no longer shows on the ladders between floors, or on anything else that doesn't sit on a build spot. Their packages could not be installed anywhere.
- Fixed: Pack up no longer shows on furniture in the shops you visit before the disaster. Pressing it there gave an error.
- If you packed up a basement entrance, a ladder or another fixture with no build spot (some lamps and workbenches too) with 0.7.0, it goes back where it was when you load the save at home. Its package, its bank entry or the copy you installed on a large spot goes away. A fixture that came with items in it, or one the story still keeps hidden, is left as it is.
- New button on Cheat Menu's Mod tests tab, "Fix the basement entrance and ladders", does the same repair right away while you're at home. If nothing is broken, it says nothing needed fixing.
- Made for Survival Log 1.1.20719.

## 0.7.0

- New: **Pack up** turns placed furniture back into its package. Click a piece you can move and its menu gets a `Pack up` entry. The package goes on a free package spot in the yard, or into the bank when the yard has none.
- A packed-up piece keeps its color, and the shop's Refund pays its current price, wherever it came from.
- Pack up is greyed out while a storage piece still holds items, and while the game won't let the piece come down (switched on, in use, a plant growing). It says why.
- Story pieces can be packed up too. Their entry warns that the story uses them.
- When you pack something up on the Layout screen, the message reminds you to leave Layout before you install it, because the game ignores clicks on yard packages there.
- Made for Survival Log 1.1.20719.

## 0.6.1

- **Warning:** needs Exiled's Toolkit 0.19.0 or newer. Update the Toolkit first.
- Now uses Exiled's Toolkit for code it shares with other mods.
- Made for Survival Log 1.1.20719.

## 0.6.0

- Each world can keep its own size limits: `LimitBySize`, `LargeSlots`, `MediumSlots`, `SmallSlots` and `DefenseSlots`. With Exiled's Toolkit 0.17.0 or newer, pick them for a new world in Customizable Difficulty, or change them for the world you're playing on the Mod Manager's Mods screen. `UiScale` stays the same for every world.
- Made for Survival Log 1.1.20151.

## 0.5.2

- Floor Plan 0.2.0 can move furniture that no longer fits its spot into the bank, keeping its color. This works for any size, even when the bank is full.
- Made for Survival Log 1.1.20151.

## 0.5.1

- **Warning:** needs Exiled's Toolkit 0.11.0 or newer. Update the Toolkit first.
- With the bank panel closed, Package Bank's messages now show as Exiled's Toolkit toasts. Those toasts also go to the Notifications history.
- Made for Survival Log 1.1.20151.

## 0.5.0

- Defense Manager 0.9.0 can install defense packages straight from the bank. Pick an empty yard square and a banked defense in its panel, and the defense is taken out onto a free package spot and installed.
- Made for Survival Log 1.1.19611.

## 0.4.0

- New: `UiScale` under Interface sets the size of Package Bank's windows by themselves, from 75% to 200%, whatever Exiled's Toolkit's UI size is. At 0, the default, they follow the Toolkit's. Needs Exiled's Toolkit 0.11.0 or newer.
- Made for Survival Log 1.1.19611.

## 0.3.4

- Fixed: the game could stutter for a moment the first time you clicked a yard package in a session.
- Made for Survival Log 1.1.19611.

## 0.3.3

- The bank panel and its pop-up messages can be drawn bigger or smaller with the UI size setting of Exiled's Toolkit 0.10.0 or newer. A change shows right away, and the panel only grows as far as it still fits on the screen.
- The HUD button and the Bank buttons in the build shop and the click menu stay the same size as the game's buttons around them.
- Made for Survival Log 1.1.19611.

## 0.3.2

- The game runs smoother with the mod installed. It now does almost no work while the bank panel, the build shop and a package's click menu are all closed, and less while they are open.
- The bank panel updates faster when a package is banked or taken out.
- Less of a stutter the first time the bank panel opens.

## 0.3.1

- The Bank entry in a package's click menu shows with the menu's other buttons, instead of a moment after them.

## 0.3.0

- A new look for the bank panel, in the warm gold style of the newer mod panels.
- A card for each shelf along the top shows how many packages are on it out of its limit, and turns red when the shelf is full.
- Click a shelf card to show only that shelf in both lists. Click it again, or Show all, to show everything.
- Both lists are grouped by shelf. A full shelf shows one note on its group.
- When the yard has no free package spot, one notice shows above the banked packages instead of a line under every Take out.
- The number of free package spots shows beside the bank's heading, and empty lists say what to do next.

## 0.2.0

- Defenses can be banked: the free starter Sandbags, Spike Barriers and the other defense packages go on a new Defenses shelf, 4 by default. New setting: `DefenseSlots`.
- The Bank entry in a yard package's menu now shows as soon as the menu opens, instead of up to a second later.
- With Exiled's Toolkit 0.6.0 or later, the HUD button lines up neatly with other mods' buttons.
- After a game update, Mod Manager can tell you if this mod may need an update.

## 0.1.0

- First release.
- A box button on the HUD opens the bank panel: bank packages from your yard and take them out again.
- Clicking a package in the yard adds a Bank entry to its menu.
- The build shop gets a Bank button beside each bought package's Refund button, and lists the banked packages below its package list with Take out.
- Size limits for large, medium and small packages, 4, 6 and 8 by default. You can change them in the config or turn them off. Story Items have no limit.
