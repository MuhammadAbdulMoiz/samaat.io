# The app rule book, rule by rule

The owner keeps one rule book for all their apps. This is where Samaat stands on each of its 124 rules, on Windows and on the phone, checked on Dec 30, 2026. Read it before changing a screen, together with [ui-audit.md](ui-audit.md).

| | Rules |
|---|---|
| **Followed** already | 58 |
| **Built** on Dec 30, 2026 | 21 |
| **Left**: needs the owner or real hardware | 2 |
| **Doesn't apply** | 43 |

Two habits come from it. An animation is a tool, not a duty: if it answers no question, leave it out and write down why. And a rule that "doesn't apply" starts to apply the day Samaat gets a server, an account or a price.

## Security

| Rule | What it asks | Samaat | Where or why |
|---|---|---|---|
| S1 | Keys and secrets out of the app and out of Git | Followed | None in either repository or its history |
| S2 | Know every key and who holds it | Followed | The only keys are the ones a phone and a computer make when they pair; each device keeps its own |
| S3 | Hash passwords, confirm emails, offer two-step sign-in | Doesn't apply | No accounts |
| S4 | Long random signing secret, no default passwords | Doesn't apply | No sign-in tokens, no default accounts |
| S5 | Remove access when someone leaves | Followed | Forgetting a phone deletes its key at once |
| S6 | Permission checks on the server | Doesn't apply | No server |
| S7 | Lock admin pages | Doesn't apply | None |
| S8 | Clean form input, SQL, XSS, CSRF | Doesn't apply | No forms, database or web pages |
| S9 | Block internal addresses in URLs people give | Doesn't apply | Samaat fetches no web address |
| S10 | CORS | Doesn't apply | No web API |
| S11 | Security headers, redirect allowlist | Doesn't apply | No website |
| S12 | Private storage and size limits for uploads | Doesn't apply | Nothing is uploaded |
| S13 | Verify webhooks | Doesn't apply | None |
| S14 | Nothing sensitive in logs | Followed | Logs and copied reports hide Bluetooth addresses |
| S15 | Package alerts | **Built** | Weekly update pull requests were on for Windows only; now for the phone too. No known vulnerable package on Dec 30, 2026 |
| S16 | Protect the main branch, scan for secrets and code problems | **Left** | Switches in GitHub Settings, only the owner can turn them on |
| S17 | Domain lock, payment fraud checks | Doesn't apply | Neither |
| S18 | Security audit before launch | Followed | `docs/decisions/2026-11-10-audit.md` |
| S19 | Exact return address after sign-in | Doesn't apply | No sign-in |
| S20 | Ask for the password before big changes | Doesn't apply | No password |
| S21 | Cryptographic random codes | Followed | `RandomNumberGenerator` everywhere |
| S22 | Imported files are hostile: cap and check | **Built** | Settings, history and catalogue files are read only up to 8 MB (`SmallFile`); shape was already checked |
| S23 | Look-alike names | Followed | `PeerText` strips direction tricks from names that other devices send |
| S24 | Keep frameworks updated | Followed | .NET 10, Avalonia 11.3; weekly update pull requests |
| S25 | Longest length for text | Followed | Names 64, messages 300; search 80 |
| S26 | Codes work once and end soon | Followed | A pairing code ends after two minutes and works once |
| S27 | Trust Google and Microsoft emails only if verified | Doesn't apply | No sign-in |
| S28 | HttpOnly cookies | Doesn't apply | No website |
| S29 | Plain errors on screen, details in a private log | **Built** | `PlainReason`. A test keeps exception text off the desktop's screens. Two messages in the phone link still show it |
| S30 | HTTPS, no test accounts or debug switches in a release | Followed | The phone link is encrypted; nothing else goes over a network |
| S31 | Constant-time compare, no slow patterns | Followed | `FixedTimeEquals`; patterns have a time limit |

## Limits

| Rule | What it asks | Samaat | Where or why |
|---|---|---|---|
| R1 | Limit how often things can be tried | Followed | At most four devices can be asking to pair at once |
| R2 | Captcha on sign-up | Doesn't apply | No sign-up |
| R3 | Refuse leaked passwords | Doesn't apply | No passwords |
| R4 | Per-user limits | Doesn't apply | No server to run up a bill on |
| R5 | Count by real connection | Followed | Counted per connection |

## Speed

| Rule | What it asks | Samaat | Where or why |
|---|---|---|---|
| P1 | Answer a tap in under 400 ms | Followed | A choice shows at once and is confirmed by the earbuds after |
| P2 | Compress what the server sends | Doesn't apply | No server |
| P3 | Save in batches | Followed | A slider sends its newest value only; history is written in one go |
| P4 | Measure the slowest step | **Left** | Needs a real phone and real earbuds |
| P5 | Cache what rarely changes | Followed | The catalogue is read once |
| P6 | Merge identical requests | Doesn't apply | No server |
| P7 | Web Vitals | Doesn't apply | No website |
| P8 | HTTP/3 | Doesn't apply | No website |
| P9 | Show the shape of the page while it loads | **Built** | The stage in outline while Samaat looks for earbuds. Before: an empty window, and "No earbuds paired yet" on the phone |
| P10 | Load pictures only when needed | Followed | A model's picture is read when that model is shown |
| P11 | Long lists in parts | Doesn't apply | A list of earbuds is short |
| P12 | Slow work in the background | Followed | Bluetooth never runs on the screen's thread |

## Data

| Rule | What it asks | Samaat | Where or why |
|---|---|---|---|
| D1 | Atomic saves | Followed | Written beside the file, then moved over it |
| D2 | Two devices change the same thing | Followed | The earbuds hold the truth: Samaat asks them after every change |
| D3 | Useful offline | Followed | It needs no internet |
| D4 | Change stored data in two steps | Followed | Settings carry a version |
| D5 | Version the API | Followed | The phone link sends its version |
| D6 | Watch the app from outside | Doesn't apply | No server |
| D7 | Practise restoring a backup | Doesn't apply | Nothing to back up: levels and settings come back by themselves |
| D8 | Start simple | Followed | No server at all |
| D9 | A time limit on every outside call | Followed | `CommandRunner`, with a plain message |

## Movement

| Rule | What it asks | Samaat | Where or why |
|---|---|---|---|
| M1 | Confirm with a pulse or a drawn check | **Built** | Copy turns into a check. Connecting already sent a ring outwards |
| M2 | Grow the tapped item into its page | **Built** | Phone: a card opens into its page (`Reveal`). On the desktop the list and the page are both in view |
| M3 | Crossfade icons that change | **Built** | `SwapIcon` |
| M4 | Lists stretch past their end | **Built** | Phone (`EdgeStretch`). A mouse wheel has no such pull |
| M5 | Reveal from where it came | **Built** | Another theme spreads from the button that was pressed |
| M6 | Dim the rest while one thing needs an answer | **Built** | While a pairing code waits, the navigation steps back. It still works |
| M7 | Give focus back after a dialog | Followed | `FocusOn` |
| M8 | Breadcrumbs, saved views, more languages | Doesn't apply | Only when the app is big enough to need them |
| M9 | Roll only the changed digits | **Built** | `RollingDigits`, on every battery level |
| M10 | Heading settles from scrambled letters | Doesn't apply | No natural place: next to pairing codes, scrambled characters could be misread |
| M11 | Lift a dragged card | Doesn't apply | Nothing is dragged |
| M12 | Group pictures that fan out | Doesn't apply | No groups of people |
| M13 | Notifications in one pile that opens | **Built** | Windows. The phone shows one message at a time |
| M14 | Swipe a row for its action | **Built** | Phone: swipe a card to connect or disconnect (`SwipeRow`) |
| M15 | Carousel with smaller side cards | Doesn't apply | No carousel |
| M16 | Rows close the gap after one goes | **Built** | `Settle` |

## Everyday use

| Rule | What it asks | Samaat | Where or why |
|---|---|---|---|
| U1 | Looks help it feel easy | Followed | The lit stage |
| U2 | Fewer choices at once | Followed | Tabs on the desktop, three on the phone |
| U3 | Big, near targets | Followed | 32 px with a mouse, 44 px with a finger; tests check |
| U4 | Works like other apps | Followed | Windows and Android conventions for back, settings and navigation |
| U5 | Small groups | Followed | Panels of a few rows |
| U6 | Quick answers | Followed | See P1 |
| U7 | Things that belong together are close | Followed | One spacing scale |
| U8 | Same look, same job | Followed | One set of styles; tests check |
| U9 | Shared area | Followed | Panels |
| U10 | What matters is biggest | Followed | The battery level |
| U11 | Details on request | Followed | Technical details, event log and help answers are closed |
| U12 | See, not remember | Followed | Every icon button has a name; keys show while Ctrl or Alt is held |
| U13 | The important one stands out | Followed | One accent, used for what is live or low |
| U14 | Good endings | Followed | The ring that runs outwards on connect |
| U15 | Show progress | Followed | The three steps of a move |
| U16 | First and last are remembered | Followed | Overview first, Settings last |
| U17 | The app carries the hard part | Followed | Models are recognised by themselves |
| U18 | Accept loose input | Followed | Help search takes any case, accents and extra spaces |
| U19 | Nothing extra | Followed | See M10: an effect without a job was left out |
| U20 | Always say what happened | Followed | Refused, timed out and read-only each say so |
| U21 | Plain words | **Built** | "Noise cancelling strength", not "ANC strength"; "Two devices at once", not "Multipoint on/off" |
| U22 | Undo and an easy way back | **Built** | Esc, Alt+Left and the mouse's back button. Forgetting a phone still asks first and can't be undone |
| U23 | Prevent slips | Followed | Forget asks first; what can't work is off, with its reason |
| U24 | Shortcuts for regulars | **Built** | Windows: noise modes, pages, devices, connect, refresh. Hold Ctrl or Alt to see them |
| U25 | Help that is easy to find | **Built** | A help page with search in both apps |

## Way of working

| Rule | What it asks | Samaat | Where or why |
|---|---|---|---|
| C1 | Turn a mistake into a test | Followed | `DesignSystemTests`, `ArchitectureTests`, `ProvenanceTests` and others |
| C2 | Write it down before building | Followed | `docs/plans`, `docs/decisions` |
| C3 | Rules as files the AI reads | **Built** | This file, and `CLAUDE.md` in both repositories |
| C4 | One step at a time, security first | Followed | One pull request per topic |
| C5 | Smallest version that works | Followed | See D8 |
| C6 | Ready-made menus and dialogs | Followed | Avalonia's own |
| C7 | One design system | Followed | `Samaat.UI`, used by both apps |
| C8 | Use the changed screen and try to break it | Followed | Done with simulated earbuds; `docs/TRY-IT.md` says what needs real ones |

## Money

| Rule | What it asks | Samaat | Where or why |
|---|---|---|---|
| $1 | Honest paywall | Doesn't apply | Samaat is free |
| $2 | Honest trial | Doesn't apply | Same |
| $3 | Judge by who stays | Doesn't apply | Same |

## Everyday input

| Rule | What it asks | Samaat | Where or why |
|---|---|---|---|
| I1 | Safe to tap twice | Followed | A button is off while its command runs |
| I2 | Emails without case | Doesn't apply | No emails |
| I3 | Any letters in names | Followed | Device names in any script |
| I4 | HEIC photos | Doesn't apply | No photos are taken in |
| I5 | Password reset email | Doesn't apply | No passwords |
| I6 | Notice when the time zone changes | **Built** | .NET keeps the zone it started in; Samaat now asks again, on the desktop every minute, on the phone when it is opened |
| I7 | Delete the account in the app | Doesn't apply | No accounts |
| I8 | Relay addresses | Doesn't apply | No emails |
| I9 | Check before trying again | Followed | After a lost answer Samaat asks the earbuds what they are on |

## Legal

| Rule | What it asks | Samaat | Where or why |
|---|---|---|---|
| L1 | Licences and credits | **Built** | Avalonia, .NET, Skia, HarfBuzz, ANGLE, the icons and Inter weren't credited, and neither app carried the licences. Both do now: About, "Whose work is inside" |
| L2 | Ask before recording | Doesn't apply | Nothing is recorded |
| L3 | Age checks | Doesn't apply | Not needed |
| L4 | Rules for uploads | Doesn't apply | Nothing is uploaded |
| L5 | Clear renewals | Doesn't apply | No payments |
| L6 | Marketing email | Doesn't apply | None |

## Left for the owner

- **S16:** in GitHub, Settings, protect `dev`, `master` and the phone's `main`, and turn on secret scanning with push protection. A weekly code scan can be added when Actions minutes allow it.
- **P4:** time opening the app, changing a noise mode and moving the earbuds on a real phone.
- **S29, U22:** the phone link's two messages with system text, and an undo after Forget, wait for the work on the link that is under way.
