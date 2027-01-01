# Draft answers for Google's forms

For Play Console, under **App content**. Based on the game's branch `all` and the test server as of 29 December 2026. Google's wording can differ a little from what is here.

**You** marks a step that only the owner may do: these are declarations to Google, so read each answer, and send it only if it is true for the build you upload.

## 1. Privacy policy

Address: `https://softora.cc/friendvale/privacy`, once that page is live. Google wants the link in the store listing **and inside the game**. The game has no such link yet (see README, "Fix first"). **You** save it.

## 2. Ads

"Does your app contain ads?" **No.** The game has no ad code. **You** declare it.

## 3. App access (sign-in details)

There is no sign-in. Choose that all parts can be used without special access. If there is a box for notes, paste this:

> No account or sign-in is needed. Tap Play to walk through the town. To try playing with friends, use two phones. On the first, open Friends, then "Get a code". On the second, open "Join a friend" and type that code. Both phones need the internet.

**You** declare it.

## 4. Content rating (the IARC questionnaire)

Category: **Game.** Email: [FILL IN: contact email address]. IARC writes to it.

| Subject | Draft answer | Why |
|---|---|---|
| Violence | **Yes** (with the build that holds branch `townsfolk`) | Realistic-looking adult townspeople can be hit with fists and by cars, also without a reason, by the player's choice. They cry out, fall, can die and lie there for about 45 seconds. Townspeople also fight each other |
| Blood, gore | No blood, no wounds | Light yellow **mayonnaise** splashes where blood would be, sticks to clothes and ground, forms a pool under a dead person and dries away. If the form asks for "blood or other fluids", say this and don't answer plain No |
| Weapons | No | Fists and cars only |
| Reward for violence | No | No points, money or tasks for it; people run away, call for help or fight back |
| Frightening scenes | Mild | Frightened people cry out, somebody may weep beside a dead person. No horror |
| Sexual content, nudity | No | People can only change between full sets of clothes |
| Bad language | **Yes, strong and often** (with the build that holds branch `townsfolk`) | The owner chose "Full swearing like GTA": townspeople swear in English and Bangla, spoken and in the subtitles ("fuck", "motherfucker" and Bangla of the same strength). No insults about religion, race, nationality, disability or sexuality, no sexual threats. All words: `tools/voices/street`, `tools/voices/talks` |
| Drugs, alcohol, tobacco | No | [CHECK: shop signs in the final town] |
| Gambling, or play that looks like it | No | |
| Can players interact or exchange content? | **Yes** | Friends see each other's figures and typed player names. No chat, voice or pictures |
| Does it share the player's real location with others? | No | Friends see only where the figure stands in the game |
| Purchases of digital goods | No | The game is free and sells nothing inside |
| Does it open the web freely? | No | |

**You** fill this in and press Submit. Do it again when the game gains chat, purchases, weapons or a story with stronger scenes.

**Fighting and death change this rating.** Don't send the form with the old answers ("No" to violence) together with a build that has the townspeople. Expect the highest
or second highest age (17 or 18 and over) for violence against people who did nothing, death and strong language together. Google's form works it out, and it differs by country. Friends can't hurt each other online in this build; if that is ever switched on, answer again.

## 5. Target audience and content

Draft: **18 and over only**, because of strong language, violence and death. Take 13-15 and 16-17 out, also where they were saved earlier, before a build with branch `townsfolk` goes to testers or players.

Choosing any age under 13 brings in Google's Families policy, with stricter rules on data and content. If the store pictures look made for small children, Google can still refuse the choice, so keep the listing's look realistic.

**You** choose and declare it. The live privacy page and terms on softora.cc still say 13: they must say 18 before that build is out. Changing them needs the owner's yes.

## 6. Data safety

Needed for closed testing too, not only for the public release. It is not needed while the game is only in internal testing.

| Question | Draft answer |
|---|---|
| Does the app collect or share the listed kinds of user data? | **Yes**, it collects (only when someone plays with friends) |
| Is all collected data encrypted on the way? | **Yes** (a `wss://` connection) |
| Can people create an account? | **No** |
| Can people ask for their data to be deleted? | **Yes, only once** the support address works and there is a tool to delete a town. Until then **No** |

| Kind of data | Collected | Shared | Handled only in memory? | Required or optional | Purpose |
|---|---|---|---|---|---|
| Personal info: **Name** (the typed player name, nicknames count) | Yes | No | No, stored while the player has a place in a town | Optional | App functionality |
| Device or other IDs: **Device or other IDs** (the hash of the key the game made for this phone) | Yes | No | No, stored | Optional | App functionality; fraud prevention, security |
| App activity: **Other actions** (where the figure is and how it moves) | Yes | No | No, the last place is stored for about 2 minutes after a dropped connection | Optional | App functionality |

Everything else: **not collected.** That covers real location, email, phone number, payment details, contacts, photos, sound, files, messages, health and web history.

Why these answers:

- **Optional**, because the whole game can be played alone and then sends nothing to our server.
- **Not shared**, because Cloudflare only runs the server for us, which Google counts as a service provider, and friends see a player only after the player chose to play together.
- **IP address:** the server uses it to connect and to count tries for about a minute, and our code doesn't store it. Google says to declare it by how it is used. We don't work out a location from it, so location stays No.
- **Judgement call:** the phone's key could also be read as "User IDs". It belongs to one installation and no account, so "Device or other IDs" fits better.

**You** submit this form.

## 7. Other declarations

| Declaration | Draft answer |
|---|---|
| Advertising ID | No [CHECK: the finished build's permission list has no `AD_ID`] |
| Government app | No |
| Financial features | None |
| Health features | None |
| News app | No |
| Sensitive permissions | None. Build 0.1.134 asks only for internet and for whether the phone is online (`ACCESS_NETWORK_STATE`), which Android gives without asking |

**You** declare each of them.
