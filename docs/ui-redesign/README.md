# Wolf-UI redesign

Rules and build list for the new interface, designed at 1920x1080.

## Build list

- [x] **1. Colors, font and button styles**
- [x] **2. Profile screen:** profiles with a lock when they need a PIN, Exit button, session cards, single-row scrolling, long names
- [x] **3. App grid and menu:** 3:4 tiles, status strips, menu placement, long lists, long names, missing artwork
- [x] **4. PIN panels and sessions:** co-op, profile, join, stop and connect, with errors shown in the panel
- [x] **5. Feedback, errors and loading:** starting, failed downloads and starts, connection error, placeholders, empty lists, update button

## Rules

- Everything works with a controller and with keyboard and mouse.
- There is only one highlight. Moving the mouse over something moves the highlight there; there is no separate hover style.
- A menu opens to the right of its tile, or to the left when there is no room. It moves up only as far as needed to stay above the button hints, and keeps its side while open. The tile keeps its size.
- The menu of a running app only offers Connect, Stop and Cancel.
- B (Esc) goes back everywhere. In the app grid it goes back to the profiles, like the Switch profile button beside the power button.
- With a mouse, the B (Esc) hint at the bottom right can be clicked to do the same. It has a button background while the mouse is in use, and gets brighter under the mouse.
- Holding a direction on a controller keeps moving the highlight, like holding an arrow key.
- When Wolf-UI starts, the logo appears in the center and moves to the top left while the profiles appear. It waits until the user's device is connected (3 seconds at most) and until the profiles are loaded. Any button, key or click skips it. It only plays on start, without sound.
- The profile screen shows the Wolf logo and name at the top left, where the app grid has its title. The logo is white and can't be selected.
- The arrows beside a long row are highlighted under the mouse like any button. A direction, or reaching the end, moves the highlight back to the items.
- Sounds: moving, accepting, pressing a key of the number pad, going back, an error and an app being ready each have their own. When several happen at once, only the most important one plays, and the highlight moving by itself is silent.
- "Start co-op" opens inside the menu, with the PIN box selected. The number pad opens when the box is pressed. Back closes one step at a time: number pad, co-op part, menu.
- A PIN being chosen for co-op is visible. PINs typed to open a profile, or to join or stop a session, show as dots.
- Digits can be typed on a keyboard at any time. The highlight then moves to the button that confirms, so Enter submits the PIN.
- Stopping a session asks for its PIN. If it has none, it asks for the owner's profile PIN on the profile screen. In the app grid, or when neither exists, it only asks for confirmation.
- Once an app is ready, the "Starting" panel counts down from 5 seconds before opening it, however long the app took to start. A new press on A skips the rest. B cancels joining and leaves the app running; only the button hint shows this, there is no button for it.
- The download percentage only counts the download. "Installing…" shows while the image is unpacked.
- "Up to date" shows for 5 seconds. "Download failed" stays until the user tries again or cancels. A failed download never opens a dialog by itself.
- An app that couldn't start keeps its strip until the user tries again or cancels, like a failed download.
- A session counts as stopped once Wolf no longer lists it, not when Wolf accepts the request.
- The "Can't connect to Wolf" screen is only for a Wolf that can't be reached. It keeps trying by itself, then goes back to the page the user was on.
- Loading placeholders appear only after about 0.3 seconds.
- Texts don't name a specific streaming client.

## Colors and sizes

| Use | Value |
| --- | --- |
| Font | Barlow 500, 600, 700 |
| Background | `#0f1519` |
| Card | `#1e282f` |
| Menu panel, border | `#34454f`, `#7b929f` |
| Section inside a menu | `#22303a` |
| Button | `#3d515c` |
| Accent, text on accent | `#f2b441`, `#1a1406` |
| Text, dimmed menu item | `#eef2f3`, `#8d9ca4` |
| Error text, error strip | `#ffb4a3`, `#5c2b24` |
| Dimmed background | `rgba(6, 9, 11, .88)` |
| App tile | 264x352, 6 per row (more on wider screens) |
| Status strip | 54 high |
| Focus ring | 5 wide, 5 away, corner radius 24 around art with radius 14, so the gap is even |

## Known limitation

Profiles and sessions each scroll in a single row. This should work well up to about 15 users (an estimate, not tested). Beyond that, a grid with several rows would be better.

## Screens

The images aren't stored in the repository. They will be added to the pull request.

### 1. Choose a profile

- Profiles
- After selecting a profile with a PIN
- Incorrect profile PIN
- Profiles with many users and sessions

### 2. Join or stop a session

- Session menu
- Joining a session with a PIN
- Incorrect session PIN
- Stopping a session with a PIN
- Stopping a session without a PIN
- Your co-op app is already running
- Connecting to it with the PIN

### 3. Browse apps

- App grid
- App menu for each status

### 4. Open an app and start co-op

- App menu
- After selecting Start co-op
- After selecting the PIN field
- Menu when the app is at the right edge
- Menu when the app is low on the screen

### 5. Feedback

- Starting an app
- App ready
- Download failed (banner only)
- After selecting the failed app
- After checking for an update

### 6. Errors

- Can’t connect to Wolf
- App couldn’t start
- App already open on another device
- Session ended before joining
- Session couldn’t be stopped

### 7. Loading

- Loading profiles
- Loading apps

### 8. Empty lists, long content and updates

- No profiles
- Profile without apps
- Long app list, scrolled
- Long app names and missing artwork
- Long profile and session names
- Wolf-UI update ready
- After selecting the update
