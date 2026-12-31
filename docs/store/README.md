# Friendvale on Google Play: texts and answers

Drafts written on 29 December 2026 from the game's branch `all` and the server's code. Nothing here is live or sent to Google. They are plain drafts, not legal advice.

| File | What |
|---|---|
| `pages/1-product.md` to `pages/5-support.md` | The five public pages on softora.cc |
| `google-forms.md` | Draft answers for Google's forms |
| `store-listing.md` | Name, descriptions, what's new, picture sizes |
| `your-steps.md` | The owner's steps in Play Console, and the plan for 12 testers |

`[FILL IN: ...]` is a gap that only the owner can fill. `[CHECK: ...]` must be compared with the finished build. This repository is public, so fill the gaps on the site and in Play Console, not here.

**Decided:** the game is free (29 December 2026).

## Done on December 30, 2026

- **Internal test:** 0.1.122 (version code 1122) is out.
- **Web pages:** live in English and Bangla at softora.cc/friendvale, and `/privacy`, `/terms`, `/delete-account`, `/support` under it. Their text now lives in the
  Softora website's repository (`apps/web/src/lib/friendvale.ts`); the drafts in `pages/` are only the history. They promise that a town is deleted within 7 days.
- **Store page:** texts, icon, banner, 8 pictures, website and contact address are saved in Play Console. The pictures are the checks' own (`docs/pictures`), not taken on a phone.
- **Data safety:** sent to Google. The answers are in `data-safety.csv`; change that file and send it again when the game or server keeps something new.
- **Closed test:** 0.1.122 waits there as a draft. The other forms in `google-forms.md`, the testers and the countries can only be set in Play Console by hand.

The owner chose on 29 December: age 13 and over, Softora of Bangladesh as the maker, answers within 7 days. On 31 December they chose fist fights, death and "Full swearing like GTA" for
the townspeople (branch `townsfolk`). That doesn't fit 13: with a build that holds that branch, the drafts now say **adults only (18 and over)**, for the owner to confirm and send. What is
saved in Play Console and live on softora.cc still says 13.

## Gaps for the owner

1. Legal name or company, and country
2. Developer name as it stands on Google Play
3. A contact email address that players may see
4. The youngest age (the drafts say 18 for the build with the townspeople, 13 before it)
5. In how many days support answers and a town is deleted
6. The Google Play link and the pages' dates, when there are any

## Fix first, in the game and on the server

Found while comparing Google's rules with the code. The first four had to come before the closed test.

1. **Done:** Settings has Privacy and Terms, which open the pages on softora.cc.
2. **Done:** the terms are named where playing with friends begins, and a tap on a friend offers Report and Block (and Remove for the town's maker). A report opens the support page with a ready-made message.
3. **Done, one choice left:** the maker can delete a town from the Friends sheet, and support can by its code (`server/README.md`). Towns nobody uses are still kept until then. Deleting them by themselves, after 30 days for example, is Mahfuz's choice.
4. **Done:** Android 16 (API level 36), as an app bundle.
5. **Unity's own hardware statistics:** `submitAnalytics` is 1 in the project settings. Unity's Analytics, ads and crash reports are off. Check on a phone that the finished game sends nothing to Unity. If it does, turn it off, or change the privacy policy and the Data safety answers.
6. **After a restart the game doesn't show a maker's old code.** They come back, and can delete the town, by typing it under Join a friend. A list of own towns would be easier.
7. **Android's backup** can copy the player name and the secret key to the player's Google account. Turn it off for the key, or keep the sentence about it in the privacy policy.
8. The game uses the **test server's** address. The public release needs its own live server.

## Credits that must be shown

All of them are already in the game's credits (`Screens/credits.txt` on branch `all`): the cars by vinish.dev (CC BY 4.0, changed), Microsoft Rocketbox (MIT notice), Carnegie Mellon's motion capture (mocap.cs.cmu.edu, NSF EIA-0196217), and the letters Anek, Crimson Pro and Inter (SIL Open Font License). The Poly Haven and ambientCG photos need no credit and get one anyway.

## Where Google's rules were read

On Google's own help pages, 29 December 2026. Some came as copies saved between 12 and 29 December. Read the page again before a step that depends on it.

- Testing for new personal accounts: https://support.google.com/googleplay/android-developer/answer/14151465
- Closed, open and internal tests: https://support.google.com/googleplay/android-developer/answer/9845334
- Target API level: https://support.google.com/googleplay/android-developer/answer/11926878
- Data safety: https://support.google.com/googleplay/android-developer/answer/10787469
- Account deletion: https://support.google.com/googleplay/android-developer/answer/13327111
- Content made by players: https://support.google.com/googleplay/android-developer/answer/9876937
- Target audience: https://support.google.com/googleplay/android-developer/answer/9867159
- App content: https://support.google.com/googleplay/android-developer/answer/9859455
- Content rating: https://support.google.com/googleplay/android-developer/answer/9859655
- Store listing: https://support.google.com/googleplay/android-developer/answer/9859152
- Pictures: https://support.google.com/googleplay/android-developer/answer/9866151
- Free and paid: https://support.google.com/googleplay/android-developer/answer/6334373
- What Google Play shows about a developer: https://support.google.com/googleplay/android-developer/answer/13628312
- Cloudflare's 30-day recovery: https://developers.cloudflare.com/durable-objects/api/sqlite-storage-api/
