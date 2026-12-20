# ShutterHawk for Android

## 0.9.1

- Slideshows already hide the status and navigation bars. There's now a **Full screen** switch in the slideshow options and in Settings if you'd rather keep them.

## 0.9.0

- **Collages are their own thing now** (Albums → **Collages**). Arrange photos however you like on a page: drag one to move it, pinch to resize and turn it (or use its corners and round handle), and tap one to bring it to the front. The bar at the bottom changes it to another photo, sends it back, straightens it, makes it fill the page or removes it. Add photos, **Tidy up**, choose the page's shape, background and gaps, undo and redo. Saved as you go; **Save as picture** puts it in Pictures/ShutterHawk.
- Start one from a selection (⋯ → **Make a collage**), from the viewer (the collage button at the top) or with **New collage**.
- Slideshows and the viewer are one photo at a time again.

## 0.8.0

- **Slideshows, your way:** choose what to show (what you were looking at, the ones you selected, all photos and videos, Favorites, an album, a folder or a person), the order (oldest, newest or shuffle), how long each stays up, whether to start again at the end, and videos (leave out, first 10 seconds, or all the way through). Remembered for next time.
- **While it plays:** tap for controls, swipe to step, press and hold to stay on one, − and + change the speed, favorite, rotate and info buttons (and the same keys as on Windows with a keyboard). The screen stays on, and a panic lock closes it at once.
- **Collages:** the viewer and slideshows can show up to 10 photos and videos at once (the grid button at the top of the viewer). Drag the borders between them to resize them, hold one to show a different photo there or open it on its own. Videos in a collage play muted. Select 2 to 10 and choose **View together** from ⋯.

## 0.7.0

- **Shutterbox is now ShutterHawk**, to match the other Bytehawk Studio apps. It updates over Shutterbox as usual and keeps everything: your library, albums, People and Locked album. In the share menu it's now "Lock with ShutterHawk", and imports go to DCIM/ShutterHawk. Locked album folders called "Shutterbox Locked album" still open.

## 0.6.0

- **People:** ShutterHawk finds the faces in your photos and groups them by who they are (Albums → People). Give someone a name once and search for it to find them anywhere. If a photo isn't them, select it and choose **Not them**; **Same person as…** puts two together.
- **Search by what's in the photo:** search for "dog", "beach", "cake" or "car" (about 1,000 kinds of things). People suggests what it found under **Things**.
- It all happens on your phone with small built-in models, the same ones as the Windows app; nothing is uploaded, and Locked album items are never looked at. ShutterHawk looks through your photos while it's open; turn it off in **Settings → People and things**.

## 0.5.0

- **Places:** every photo with a location on a map (OpenStreetMap). Pins group photos taken close together and split as you zoom in; tap one to see its photos. ShutterHawk reads locations from the photos in the background (allow "access to photo locations" when Android asks).
- **On this day:** photos and videos taken on today's date in earlier years, at the top of Photos and in Albums.

## 0.4.0

Locked album:

- **Works on a PC and a phone at once through a cloud folder.** Each item's details now have their own encrypted file, so changes made on different devices merge instead of overwriting each other (a sync app's conflict copies are sorted out too). Albums from 0.3.0 open as before, and 0.3.0 can still read what's added.
- **Keep it out of screenshots:** while it's unlocked, screenshots and screen recordings come out black and the recent-apps preview is blank (on by default).
- **Lock as soon as you leave** ShutterHawk (optional), **lock when the phone is put face down** (optional), and a lock button that also takes you back to Photos.
- **Hide the Locked tab:** open it by pressing and holding "Photos" at the top, or by typing your PIN or password in search.
- **Lock with ShutterHawk** from Android's share menu, and a **camera** in the Locked album whose photos go straight in without touching the gallery.
- **Share for a moment:** sends temporary decrypted copies, deleted when the album locks.
- **Wrong guesses:** after 5 wrong guesses in a row ShutterHawk makes you wait, longer each time; every wrong guess on any device is logged and you're told about them when you unlock. Optionally, the front camera **photographs wrong guesses**, encrypted so only you can see them.
- **Albums with their own PIN or password**, re-encrypted with their own key.
- **Captions, tags, favorites and search** inside the Locked album, all encrypted.
- **Check the album** (every file decrypts) and **get a new recovery key** in Settings.

## 0.3.0

The first ShutterHawk for Android, with everything ShutterHawk 0.3.0 for Windows has:

- **Your photos and videos**: everything in your phone's gallery, newest first, grouped by day, month or year (each day shows the folder it came from). Videos have their own section, apart from your photos. Choose which folders ShutterHawk shows in Settings → Folders.
- **Viewer**: swipe between photos, pinch or double-tap to zoom, play videos (play/pause, seek, mute), favorite, rotate (remembered in ShutterHawk; the file isn't changed), share, open in another app to edit, delete.
- **Details**: date, camera, lens and exposure, size, location with a map link, folder, caption and tags.
- **Search** names, folders, tags, captions, cameras, albums, months and years. Several words narrow it down.
- **Albums** of your own (rename, delete, pick a cover), **Favorites**, **Recently added**, **Folders** and **Trash** (emptying it deletes from your phone, into Android's own trash where it has one).
- **Slideshow** of everything, an album or a selection, oldest first, with crossfades.
- **Import** a folder (a camera card or USB drive with an adapter) or chosen files into date folders (DCIM/ShutterHawk/2026/2026-10-14), skipping what you already have, and optionally clearing the card afterwards.
- **Easy selecting**: tap the check circles, long-press and drag across tiles (it scrolls as you go), Select on a day's heading, Select all.
- **Locked album**: an encrypted album opened with a PIN or password, and your fingerprint or face. Copy to Locked album or Move to Locked album (encrypted and checked before the original is deleted), albums inside it, restore, delete, auto-lock, change PIN, recovery key, move it to another folder.
- **Open existing Locked albums**: it's the same format as ShutterHawk for Windows. Copy the "ShutterHawk Locked album" folder from your PC to your phone (or the other way) and open it with its PIN, password or recovery key.
- **Updates from GitHub**: Settings → Updates → Check for updates downloads the new version and opens Android's installer. ShutterHawk also checks once a day.
- Dark (the default) or light theme, five accent colours, small/medium/large thumbnails.
