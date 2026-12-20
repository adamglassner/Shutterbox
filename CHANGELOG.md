# Changelog

## 0.9.1

- **Slideshows fill the whole screen**: no title bar, no taskbar, just your photos. When the slideshow stops you're back in the window as it was. Turn it off with **Full screen** in the slideshow options or in Settings.
- **F11** (or the new button at the top of the viewer) goes in and out of full screen any time you're looking at photos. **Esc** leaves full screen first, then closes the viewer.

## 0.9.0

- **Collages are their own thing now**, under **Collages** in the sidebar. A collage is a page you arrange however you like: drag photos anywhere, resize them from their corners (or with the mouse wheel), turn them with the round handle, and put one on top of another. Click a photo to bring it to the front; its little toolbar changes it to another photo, moves it forward or back, straightens it, makes it fill the page or removes it. **Add photos**, **Tidy up** (an even grid again), the page's **Shape** (wide, standard, square, portrait, tall), **Background** colour and the gaps around photos. **Ctrl+Z** undoes and **Ctrl+Y** redoes. Everything is saved as you go, and **Save as picture** makes a PNG or JPEG.
- Start one from a selection (right-click → **Make a collage**), from the viewer (**C**, or the new button at the top), or with **New collage**. Videos in a collage play muted. Locked album items can't go in a collage.
- Slideshows and the viewer are one photo at a time again (collages aren't part of them any more).

## 0.8.0

- **Slideshows, your way.** Press **F5** (or the slideshow button) to choose what to show: what's on screen, the photos you selected, all photos and videos, Favorites, an album, a folder or a person. Then pick the order (oldest first, newest first or shuffle), how long each one stays up, whether to start again at the end, and what to do with videos (leave them out, play the first 10 seconds, or play them all the way through). ShutterHawk remembers your choices.
- **While a slideshow plays:** ← and → step, **Space** pauses, hold **Shift** (or the mouse button) to stay on one, **+** and **−** change the speed, **F** favorite, **R** rotate, **I** keeps the info on screen, **Esc** stops. The screen doesn't go to sleep, and the panic key (Ctrl+Alt+L) closes it at once.
- **Collages:** the viewer and slideshows can show up to 10 photos and videos at once (the new button at the top of the viewer, or Ctrl+2 to Ctrl+0). Drag the borders between them to make any of them bigger or smaller (ShutterHawk remembers your sizes), use ⇄ on a photo to show a different one there, or double-click one to open it on its own. Videos in a collage play muted. Select 2 to 10 photos and right-click → **View together** to see just those.

## 0.7.0

- **Shutterbox is now ShutterHawk**, to match the other Bytehawk Studio apps. Same app, same features: your library, albums, tags, People and Locked album come along on their own (the first time it starts, ShutterHawk moves %APPDATA%\Shutterbox to %APPDATA%\ShutterHawk). The program is now ShutterHawk.exe and the right-click entry in File Explorer is "Lock with ShutterHawk". Locked album folders called "Shutterbox Locked album" still open, and Windows Hello keeps working.

## 0.6.0

- **People:** ShutterHawk finds the faces in your photos and groups them by who they are. Give someone a name once and type it in search to find them anywhere. If a photo isn't them, select it and choose **Not them**; **Same person as** puts two together.
- **Search by what's in the photo:** search for "dog", "beach", "cake" or "car" (about 1,000 kinds of things). The People page suggests what it found under **Things**.
- It all happens on your PC with small built-in models (YuNet, SFace and MobileNetV2 from OpenCV Zoo); nothing is uploaded, and Locked album items are never looked at. ShutterHawk looks through your library in the background at low priority; turn it off in **Settings → People and things**.

## 0.5.0

- **Places:** every photo with a location on a map (OpenStreetMap). Drag to move, scroll to zoom; pins group photos taken close together and split as you zoom in. Click one to see its photos. Map tiles are cached on your PC.
- **On this day:** photos and videos taken on today's date in earlier years, in the sidebar.

## 0.4.0

Locked album:

- **Works on a PC and a phone at once through a cloud folder.** Each item's details now have their own encrypted file, so changes made on different devices merge instead of overwriting each other (sync apps' conflict copies are sorted out too). It's the same format as ShutterHawk for Android. Albums from 0.3.0 open as before, and 0.3.0 can still read what's added.
- **Kept out of screenshots, recordings and screen sharing** while it's unlocked (on by default).
- **Lock it when you leave:** when ShutterHawk is minimized, you switch to another app or Windows locks (optional). **Ctrl+Alt+L** anywhere locks it and hides ShutterHawk.
- **Hide Locked in the sidebar:** open it with Ctrl+Shift+L, or by typing your PIN or password in search and pressing Enter.
- **Lock with ShutterHawk** when you right-click photos and videos in File Explorer (Windows 11: Show more options).
- **Share for a moment:** Copy or Open with… makes temporary decrypted copies, deleted when it locks.
- **Wrong guesses:** after 5 wrong guesses in a row ShutterHawk makes you wait, longer each time; every wrong guess on any device is logged, and you're told about them when you unlock. Optionally, the camera **photographs wrong guesses**, encrypted so only you can see them.
- **Albums with their own PIN or password**, re-encrypted with their own key.
- **Captions, tags, favorites and search** for Locked album items, all encrypted.
- **Check the album** (every file decrypts) and **get a new recovery key** in Settings.

## 0.3.0 (2026-11-22)

- **Albums inside the Locked album.** Tabs at the top of the Locked album: All, your albums, and New album. Add locked items to albums, remove them, rename or delete an album (its items stay in the Locked album). Album names are encrypted with everything else and only show while it's unlocked.
- **Copy to Locked album or Move to Locked album.** Both are in the Lock menu (selection bar) and the right-click menu, straight into any of its albums. **Copy** leaves your originals where they are. **Move** encrypts each item, checks the encrypted copy decrypts back exactly, and only then deletes the original from your PC (not to the Recycle Bin, so no unlocked copy is left behind).
- **Selecting lots of photos and videos is much easier:**
  - a **check circle** on every tile (it shows when you point at one): click it to add or remove that item, no Ctrl needed;
  - **Select mode** (the check button at the top): every click adds or removes, and dragging across tiles selects them all;
  - **drag a box** from any empty space to select everything it touches; it scrolls when you reach the top or bottom, and Ctrl adds to what's already selected;
  - **Select all** in the selection bar, **Select** on each day, and **Space** to add or remove the photo you're on with the keyboard (Shift+arrows still extend).

## 0.2.0 (2026-11-22)

- **Videos.** ShutterHawk now finds the videos in your folders (MP4, MOV, M4V, WMV, AVI, MKV, WebM, 3GP, MTS and more) and keeps them in their own **Videos** section, so the Photos timeline stays photos only. Video tiles show their length, and the viewer plays them with play/pause, a seek bar and mute. Importing from a camera or phone brings its videos along too. Slideshows skip videos.
- **Locked album.** Copy photos and videos into an encrypted album that can only be opened in ShutterHawk. Unlock it with a **PIN**, a **password** or **Windows Hello** (fingerprint, face or Windows PIN), the same way WillowWallet does. A recovery key, shown once when you set it up, gets you in if you forget your PIN or password.
  - Everything is encrypted with AES-256-GCM, in 1 MB pieces so long videos are fine, and names, dates and thumbnails are encrypted too. Nothing in the album can be opened outside ShutterHawk.
  - Choose **Lock** on any selection, drag photos onto **Locked** in the sidebar, or use **Add files**. Your originals stay where they are; ShutterHawk offers to move them to the Recycle Bin afterwards.
  - It locks itself after a few minutes without use (you choose how long), when you click Lock now, and when you close ShutterHawk.
  - **Restore** decrypts items back to a folder; **Delete** removes them from the album for good.
  - **Take it with you.** The album is one folder. Move it into OneDrive, Dropbox, Google Drive or onto a USB drive from Settings, and on another PC choose "Use a Locked album from another PC" and unlock it with your PIN, password or recovery key.
- The details panel shows a video's length.

## 0.1.0 (2026-11-12)

First release of ShutterHawk, a photo organizer for Windows 10 and 11. Everything stays on your PC; the ShutterHawk Server comes in a later version.

- **Your folders, your files.** Point ShutterHawk at the folders where your pictures already are (your Pictures folder, an external drive…). It finds every photo in them and their subfolders, and notices new, changed and deleted photos while it's open. Your files are never moved or changed.
- **Timeline.** All your photos, newest first, grouped by day, month or year. Each day shows the folder it came from. Small, medium or large thumbnails.
- **Details panel.** Date taken, camera, lens, exposure, size, GPS location (with a map link) and folder. Add a caption and tags.
- **Search** by file name, folder, tag, caption, camera, album, month or year.
- **Favorites, albums and Trash.** Mark favorites with F. Make albums and drag photos onto them in the sidebar. Deleted photos wait in Trash; emptying it moves the files to the Windows Recycle Bin.
- **Viewer and slideshow.** Full-window viewer with zoom and pan, next and previous, rotate, favorite, and a slideshow with crossfades.
- **Import** from a camera card, phone or folder. ShutterHawk copies the photos into date folders and skips the ones you already have.
- **Reads** JPEG, PNG, GIF, BMP, TIFF, WebP and more. HEIC, AVIF and camera RAW files work when their Windows extensions from the Microsoft Store are installed.
- Dark and Light themes with five accent colours, and keyboard shortcuts for everything.
