import 'dart:async';
import 'dart:io';
import 'dart:math';

import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:video_player/video_player.dart';

import '../app.dart';
import '../models.dart';
import '../native.dart';
import '../settings.dart';
import '../theme.dart';
import '../widgets.dart';
import 'collage.dart';

/// Puts a slideshow's items in order and leaves out what shouldn't be in it (the same rules as the Windows app).
List<Item> prepareSlideshow(Iterable<Item> items, {required String order, required String videos}) {
  final seen = <String>{};
  final list = [for (final i in items) if ((videos != 'none' || !i.isVideo) && seen.add(i.id)) i];
  switch (order) {
    case 'newest':
      list.sort((a, b) => b.taken.compareTo(a.taken));
    case 'shuffle':
      list.shuffle(Random());
    default:
      list.sort((a, b) => a.taken.compareTo(b.taken));
  }
  return list;
}

/// The next screenful's first index, or null at the end of a slideshow that doesn't loop.
int? nextPage(int index, int step, int perPage, int count, {required bool loop}) {
  var next = index + step * perPage;
  if (next >= count) return loop ? 0 : null;
  if (next < 0) {
    if (index > 0) return 0;
    return loop ? (count - 1) ~/ perPage * perPage : 0;
  }
  return next;
}

/// One after another (or a collage at a time), with crossfades. Tap for controls; swipe to step; press and hold to
/// stay on one; − and + change the speed. Videos play, for their first seconds or all the way through. The screen
/// stays on, and a panic lock closes it at once.
class SlideshowScreen extends StatefulWidget {
  const SlideshowScreen({super.key, required this.items});
  final List<Item> items;

  @override
  State<SlideshowScreen> createState() => _SlideshowScreenState();
}

class _SlideshowScreenState extends State<SlideshowScreen> {
  int _i = 0;
  Timer? _timer;
  bool _paused = false, _holding = false, _controls = false, _info = false, _ended = false;
  late int _atOnce;
  final _focus = FocusNode();
  AppState? _app;

  Settings get _s => AppScope.read(context).settings;
  List<Item> get _page => widget.items.sublist(_i, min(_i + _atOnce, widget.items.length));
  bool get _collage => _atOnce > 1;

  @override
  void initState() {
    super.initState();
    SystemChrome.setEnabledSystemUIMode(SystemUiMode.immersiveSticky);
    Native.keepScreenOn(true);
    _app = AppScope.read(context);
    _app!.panics.addListener(_panic);
    _atOnce = _app!.settings.photosAtOnce;
    WidgetsBinding.instance.addPostFrameCallback((_) => _schedule());
  }

  void _panic() {
    if (mounted) Navigator.of(context).pop();
  }

  @override
  void dispose() {
    _timer?.cancel();
    _app?.panics.removeListener(_panic);
    Native.keepScreenOn(false);
    SystemChrome.setEnabledSystemUIMode(SystemUiMode.edgeToEdge);
    _focus.dispose();
    super.dispose();
  }

  /// How long this screenful stays up; null means until its video ends.
  Duration? get _length {
    final page = _page;
    if (!_collage && page.isNotEmpty && page.first.isVideo) {
      return _s.slideshowVideos == 'whole' ? null : const Duration(seconds: Settings.clipSeconds);
    }
    return Duration(seconds: _s.slideshowSeconds);
  }

  void _schedule() {
    _timer?.cancel();
    if (_paused || _holding || _ended || !mounted) return;
    final d = _length;
    if (d != null) _timer = Timer(d, () => _go(1));
  }

  void _go(int step) {
    if (!mounted || widget.items.isEmpty) return;
    final app = AppScope.read(context);
    app.touch();
    final next = nextPage(_i, step, _atOnce, widget.items.length, loop: _s.slideshowLoop);
    if (next == null) {
      _timer?.cancel();
      setState(() {
        _ended = true;
        _controls = true;
      });
      toast(context, 'That\'s the end of the slideshow.');
      return;
    }
    setState(() {
      _i = next;
      _ended = false;
    });
    // load the next screenful ahead of time
    final ahead = nextPage(_i, 1, _atOnce, widget.items.length, loop: true) ?? 0;
    for (final it in widget.items.skip(ahead).take(_atOnce)) {
      if (!it.isVideo) precacheImage(_collage ? app.thumbnail(it, 1024) : app.full(it), context).ignore();
    }
    _schedule();
  }

  void _togglePause() {
    setState(() {
      _paused = !_paused;
      if (_ended && !_paused) {
        _ended = false;
        _i = 0;
      }
    });
    _paused ? _timer?.cancel() : _schedule();
  }

  void _hold(bool on) {
    if (_holding == on) return;
    setState(() => _holding = on);
    on ? _timer?.cancel() : _schedule();
  }

  static const _speeds = [2, 3, 4, 5, 6, 8, 10, 12, 15, 20, 30, 45, 60];

  void _speed(int faster) {
    var i = _speeds.indexWhere((s) => s >= _s.slideshowSeconds);
    if (i < 0) i = _speeds.length - 1;
    final next = _speeds[(i - faster).clamp(0, _speeds.length - 1)];
    _s.update((s) => s.slideshowSeconds = next);
    toast(context, next >= 60 ? 'Each one for a minute' : 'Each one for $next seconds');
    _schedule();
  }

  Future<void> _favorite() async {
    if (_collage) return toast(context, 'Favorites and rotating are for one photo at a time.');
    final app = AppScope.read(context);
    final i = _page.first;
    if (i.locked) {
      await app.vault.setDetails(i, favorite: !i.favorite);
    } else {
      app.library.toggleFavorite(i);
    }
    if (mounted) setState(() {});
  }

  Future<void> _rotate() async {
    if (_collage) return toast(context, 'Favorites and rotating are for one photo at a time.');
    final app = AppScope.read(context);
    final i = _page.first;
    if (i.locked) {
      await app.vault.rotate(i, 90);
    } else {
      app.library.rotate([i], 90);
    }
    if (mounted) setState(() {});
  }

  KeyEventResult _key(FocusNode _, KeyEvent e) {
    final k = e.logicalKey;
    if (k == LogicalKeyboardKey.shiftLeft || k == LogicalKeyboardKey.shiftRight) {
      if (e is KeyDownEvent) _hold(true);
      if (e is KeyUpEvent) _hold(false);
      return KeyEventResult.handled;
    }
    if (e is! KeyDownEvent) return KeyEventResult.ignored;
    if (k == LogicalKeyboardKey.arrowRight || k == LogicalKeyboardKey.pageDown) {
      _go(1);
    } else if (k == LogicalKeyboardKey.arrowLeft || k == LogicalKeyboardKey.pageUp) {
      _go(-1);
    } else if (k == LogicalKeyboardKey.space || k == LogicalKeyboardKey.mediaPlayPause) {
      _togglePause();
    } else if (k == LogicalKeyboardKey.equal || k == LogicalKeyboardKey.add || k == LogicalKeyboardKey.numpadAdd) {
      _speed(1);
    } else if (k == LogicalKeyboardKey.minus || k == LogicalKeyboardKey.numpadSubtract) {
      _speed(-1);
    } else if (k == LogicalKeyboardKey.keyF) {
      _favorite();
    } else if (k == LogicalKeyboardKey.keyR) {
      _rotate();
    } else if (k == LogicalKeyboardKey.keyI) {
      setState(() => _info = !_info);
    } else if (k == LogicalKeyboardKey.escape) {
      Navigator.of(context).pop();
    } else {
      return KeyEventResult.ignored;
    }
    return KeyEventResult.handled;
  }

  String get _counter {
    final n = widget.items.length;
    final page = _page;
    var t = page.length > 1 ? '${_i + 1}–${_i + page.length} of $n' : '${_i + 1} of $n';
    if (_holding) {
      t += '  ·  Holding';
    } else if (_ended) {
      t += '  ·  The end';
    } else if (_paused) {
      t += '  ·  Paused';
    }
    return t;
  }

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    if (widget.items.isEmpty) return const Scaffold(backgroundColor: Colors.black);
    final page = _page;
    final first = page.first;
    final Widget stage;
    if (_collage) {
      stage = CollageView(
        key: ValueKey('page:$_i:$_atOnce'),
        items: page,
        shape: CollageShape.load(_s.collageSizes['${page.length}'], page.length),
        editable: false,
      );
    } else if (first.isVideo) {
      stage = _SlideVideo(key: ValueKey('v:${first.id}:$_i'), item: first, onEnded: () {
        if (_s.slideshowVideos == 'whole' && !_paused && !_holding) _go(1);
      }, onFailed: () {
        if (!_paused && !_holding) _timer = Timer(Duration(seconds: _s.slideshowSeconds), () => _go(1));
      });
    } else {
      stage = RotatedBox(
        key: ValueKey('${first.id}:$_i:${first.rotation}'),
        quarterTurns: (first.rotation ~/ 90) % 4,
        child: Image(image: app.full(first), fit: BoxFit.contain, gaplessPlayback: true, errorBuilder: (_, __, ___) => const SizedBox()),
      );
    }
    final fav = !_collage && app.isFavorite(first);
    final showControls = _controls || _info;
    return Focus(
      focusNode: _focus,
      autofocus: true,
      onKeyEvent: _key,
      child: Scaffold(
        backgroundColor: Colors.black,
        body: GestureDetector(
          behavior: HitTestBehavior.opaque,
          onTap: () => setState(() => _controls = !_controls),
          onHorizontalDragEnd: (d) => _go((d.primaryVelocity ?? 0) > 0 ? -1 : 1),
          onLongPressStart: (_) => _hold(true),
          onLongPressEnd: (_) => _hold(false),
          onLongPressCancel: () => _hold(false),
          child: Stack(fit: StackFit.expand, children: [
            AnimatedSwitcher(duration: const Duration(milliseconds: 900), child: stage),
            if (showControls)
              Positioned(
                left: 0,
                right: 0,
                top: 0,
                child: Container(
                  decoration: const BoxDecoration(gradient: LinearGradient(begin: Alignment.topCenter, end: Alignment.bottomCenter, colors: [Color(0xAA000000), Color(0x00000000)])),
                  padding: EdgeInsets.fromLTRB(16, MediaQuery.of(context).padding.top + 12, 16, 24),
                  child: Text(
                    _collage
                        ? '${page.length} photos and videos  ·  ${formatDay(page.map((x) => x.taken).reduce((a, b) => a.isBefore(b) ? a : b))}'
                        : '${formatDay(first.taken)}  ·  ${formatTime(first.taken)}  ·  ${first.name}',
                    maxLines: 1,
                    overflow: TextOverflow.ellipsis,
                    style: const TextStyle(color: Colors.white, shadows: [Shadow(blurRadius: 6)]),
                  ),
                ),
              ),
            if (_holding && !showControls)
              Positioned(
                top: MediaQuery.of(context).padding.top + 16,
                right: 16,
                child: const _Badge(icon: Icons.pan_tool_alt_outlined, text: 'Holding'),
              ),
            if (showControls)
              Positioned(
                left: 0,
                right: 0,
                bottom: 0,
                child: Container(
                  color: Colors.black54,
                  child: SafeArea(
                    top: false,
                    child: Column(mainAxisSize: MainAxisSize.min, children: [
                      Padding(padding: const EdgeInsets.only(top: 8), child: Text(_counter, style: const TextStyle(color: Colors.white70, fontSize: 12.5))),
                      Wrap(alignment: WrapAlignment.center, children: [
                        _btn(Icons.close, 'Stop', () => Navigator.of(context).pop()),
                        _btn(Icons.skip_previous, 'Previous', () => _go(-1)),
                        _btn(_paused || _ended ? Icons.play_arrow : Icons.pause, _paused || _ended ? 'Play' : 'Pause', _togglePause),
                        _btn(Icons.skip_next, 'Next', () => _go(1)),
                        _btn(Icons.remove, 'Slower', () => _speed(-1)),
                        _btn(Icons.add, 'Faster', () => _speed(1)),
                        if (!_collage) _btn(fav ? Icons.favorite : Icons.favorite_border, 'Favorite', _favorite, color: fav ? const Color(0xFFFF7A7A) : Colors.white),
                        if (!_collage && !first.isVideo) _btn(Icons.rotate_right, 'Rotate', _rotate),
                        _btn(_info ? Icons.info : Icons.info_outline, _info ? 'Hide info' : 'Keep info on screen', () => setState(() => _info = !_info)),
                      ]),
                    ]),
                  ),
                ),
              ),
          ]),
        ),
      ),
    );
  }

  Widget _btn(IconData icon, String tip, VoidCallback onTap, {Color color = Colors.white}) =>
      IconButton(color: color, icon: Icon(icon), tooltip: tip, onPressed: onTap);
}

class _Badge extends StatelessWidget {
  const _Badge({required this.icon, required this.text});
  final IconData icon;
  final String text;

  @override
  Widget build(BuildContext context) => Container(
        padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 5),
        decoration: BoxDecoration(color: Colors.black54, borderRadius: BorderRadius.circular(14)),
        child: Row(mainAxisSize: MainAxisSize.min, children: [
          Icon(icon, color: Colors.white, size: 16),
          const SizedBox(width: 6),
          Text(text, style: const TextStyle(color: Colors.white, fontSize: 12.5)),
        ]),
      );
}

/// A video in a slideshow: plays with sound and says when it's over.
class _SlideVideo extends StatefulWidget {
  const _SlideVideo({super.key, required this.item, required this.onEnded, required this.onFailed});
  final Item item;
  final VoidCallback onEnded, onFailed;

  @override
  State<_SlideVideo> createState() => _SlideVideoState();
}

class _SlideVideoState extends State<_SlideVideo> {
  VideoPlayerController? _c;
  File? _temp;
  bool _done = false;

  @override
  void initState() {
    super.initState();
    _start();
  }

  Future<void> _start() async {
    final app = AppScope.read(context);
    try {
      File? f;
      if (widget.item.locked) {
        f = _temp = await app.vault.decryptForPlayback(widget.item);
      } else {
        f = await app.source.file(widget.item);
      }
      if (f == null) throw const FileSystemException('not found');
      final c = VideoPlayerController.file(f);
      await c.initialize();
      if (!mounted) {
        await c.dispose();
        return;
      }
      c.addListener(() {
        final v = c.value;
        if (!_done && v.isInitialized && v.duration > Duration.zero && v.position >= v.duration - const Duration(milliseconds: 150) && !v.isPlaying) {
          _done = true;
          widget.onEnded();
        }
      });
      setState(() => _c = c);
      await c.play();
    } catch (_) {
      if (mounted) widget.onFailed();
    }
  }

  @override
  void dispose() {
    _c?.dispose();
    final t = _temp;
    if (t != null) {
      Future<void>.delayed(const Duration(milliseconds: 300), () async {
        try {
          if (await t.exists()) await t.delete();
        } catch (_) {}
      });
    }
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    final c = _c;
    final i = widget.item;
    if (c == null || !c.value.isInitialized) {
      return RotatedBox(quarterTurns: (i.rotation ~/ 90) % 4, child: Image(image: app.thumbnail(i, 1024), fit: BoxFit.contain, errorBuilder: (_, __, ___) => const SizedBox()));
    }
    return Center(
      child: RotatedBox(
        quarterTurns: (i.rotation ~/ 90) % 4,
        child: AspectRatio(aspectRatio: c.value.aspectRatio == 0 ? 16 / 9 : c.value.aspectRatio, child: VideoPlayer(c)),
      ),
    );
  }
}

/// Before a slideshow: what to show and how. Every choice is remembered.
class SlideshowOptionsScreen extends StatefulWidget {
  const SlideshowOptionsScreen({super.key, required this.these, this.theseLabel, this.preferred});

  /// What you were looking at (or had selected) when you asked for a slideshow.
  final List<Item> these;
  final String? theseLabel;
  final String? preferred;

  @override
  State<SlideshowOptionsScreen> createState() => _SlideshowOptionsScreenState();
}

class _SlideshowOptionsScreenState extends State<SlideshowOptionsScreen> {
  late String _kind; // these, all, favorites, album, folder, person
  String? _album, _folder, _person;

  @override
  void initState() {
    super.initState();
    final pref = widget.preferred ?? (widget.these.isNotEmpty ? 'these' : AppScope.read(context).settings.slideshowSource);
    final parts = pref.split(':');
    _kind = parts.first;
    if (_kind == 'these' && widget.these.isEmpty) _kind = 'all';
    if (parts.length > 1) {
      final id = parts.sublist(1).join(':');
      if (_kind == 'album') _album = id;
      if (_kind == 'folder') _folder = id;
      if (_kind == 'person') _person = id;
    }
  }

  String get _key => switch (_kind) {
        'album' => 'album:$_album',
        'folder' => 'folder:$_folder',
        'person' => 'person:$_person',
        _ => _kind,
      };

  List<Item> _items(AppState app) {
    final lib = app.library;
    switch (_kind) {
      case 'these':
        return widget.these;
      case 'all':
        return lib.visible;
      case 'favorites':
        return lib.favorites;
      case 'album':
        final a = lib.albums.where((a) => a.id == _album).firstOrNull;
        return a == null ? const [] : lib.inAlbum(a);
      case 'folder':
        return _folder == null ? const [] : lib.inFolder(_folder!);
      case 'person':
        final ids = app.people?.photosOf(_person ?? '') ?? const <String>[];
        return [for (final id in ids) lib.byIdFast(id)].whereType<Item>().where((i) => !lib.isTrashed(i)).toList();
    }
    return const [];
  }

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    final s = app.settings;
    final p = Palette.of(context);
    final lib = app.library;
    final albums = lib.albums;
    final folders = lib.folders;
    final people = app.people?.list((id) => lib.byIdFast(id) != null).where((v) => v.person.named).toList() ?? const [];
    _album ??= albums.isEmpty ? null : albums.first.id;
    _folder ??= folders.isEmpty ? null : folders.first.$1;
    _person ??= people.isEmpty ? null : people.first.person.id;
    final items = _items(app);
    final playable = prepareSlideshow(items, order: 'oldest', videos: s.slideshowVideos).length;

    Widget choice(String kind, String label, {Widget? extra}) => Column(children: [
          RadioListTile<String>(value: kind, groupValue: _kind, title: Text(label), onChanged: (v) => setState(() => _kind = v!)),
          if (_kind == kind && extra != null) Padding(padding: const EdgeInsets.fromLTRB(72, 0, 16, 8), child: extra),
        ]);
    Widget dropdown(String? value, List<(String, String)> options, ValueChanged<String?> onChanged) => DropdownButton<String>(
          value: value,
          isExpanded: true,
          items: [for (final (id, name) in options) DropdownMenuItem(value: id, child: Text(name, overflow: TextOverflow.ellipsis))],
          onChanged: (v) => setState(() => onChanged(v)),
        );

    return ListenableBuilder(
      listenable: s,
      builder: (context, _) => Scaffold(
        appBar: AppBar(title: const Text('Slideshow')),
        body: ListView(children: [
          const SectionTitle('Show'),
          if (widget.these.isNotEmpty) choice('these', widget.theseLabel ?? 'What you were looking at (${widget.these.length})'),
          choice('all', 'All photos and videos'),
          choice('favorites', 'Favorites'),
          if (albums.isNotEmpty) choice('album', 'An album', extra: dropdown(_album, [for (final a in albums) (a.id, a.name)], (v) => _album = v)),
          if (folders.isNotEmpty) choice('folder', 'A folder', extra: dropdown(_folder, [for (final f in folders) (f.$1, '${f.$2} (${f.$3.length})')], (v) => _folder = v)),
          if (people.isNotEmpty) choice('person', 'A person', extra: dropdown(_person, [for (final v in people) (v.person.id, v.person.name!)], (v) => _person = v)),
          Padding(
            padding: const EdgeInsets.fromLTRB(16, 4, 16, 8),
            child: Text(playable == 0 ? 'Nothing to show there.' : playable == 1 ? '1 to show' : '$playable to show', style: TextStyle(color: p.text3)),
          ),
          const SectionTitle('How'),
          Padding(
            padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 6),
            child: SegmentedButton<String>(
              segments: const [
                ButtonSegment(value: 'oldest', label: Text('Oldest first')),
                ButtonSegment(value: 'newest', label: Text('Newest first')),
                ButtonSegment(value: 'shuffle', label: Text('Shuffle'), icon: Icon(Icons.shuffle)),
              ],
              selected: {s.slideshowOrder},
              onSelectionChanged: (v) => s.update((x) => x.slideshowOrder = v.first),
            ),
          ),
          ListTile(
            title: Text(s.slideshowSeconds >= 60 ? 'Each one for a minute' : 'Each one for ${s.slideshowSeconds} seconds'),
            subtitle: Slider(value: s.slideshowSeconds.toDouble().clamp(2, 60), min: 2, max: 60, divisions: 58, onChanged: (v) => s.update((x) => x.slideshowSeconds = v.round())),
          ),
          ListTile(
            title: const Text('On screen'),
            trailing: DropdownButton<int>(
              value: s.photosAtOnce,
              items: [for (var n = 1; n <= CollageShape.max; n++) DropdownMenuItem(value: n, child: Text(n == 1 ? 'One at a time' : '$n at once'))],
              onChanged: (v) => s.update((x) => x.photosAtOnce = v ?? 1),
            ),
          ),
          ListTile(
            title: const Text('Videos'),
            trailing: DropdownButton<String>(
              value: s.slideshowVideos,
              items: const [
                DropdownMenuItem(value: 'none', child: Text('Leave them out')),
                DropdownMenuItem(value: 'clip', child: Text('First ${Settings.clipSeconds} seconds')),
                DropdownMenuItem(value: 'whole', child: Text('All the way through')),
              ],
              onChanged: (v) => s.update((x) => x.slideshowVideos = v ?? 'clip'),
            ),
          ),
          SwitchListTile(title: const Text('Start again at the end'), value: s.slideshowLoop, onChanged: (v) => s.update((x) => x.slideshowLoop = v)),
          Padding(
            padding: const EdgeInsets.fromLTRB(16, 8, 16, 8),
            child: Text('While it plays: tap for controls, swipe to step, press and hold to stay on one, − and + change the speed. The screen stays on.', style: TextStyle(color: p.text3, height: 1.35)),
          ),
          Padding(
            padding: const EdgeInsets.fromLTRB(16, 8, 16, 32),
            child: FilledButton.icon(
              icon: const Icon(Icons.play_arrow),
              label: const Text('Start'),
              onPressed: playable == 0
                  ? null
                  : () {
                      s.update((x) => x.slideshowSource = _key);
                      final list = prepareSlideshow(items, order: s.slideshowOrder, videos: s.slideshowVideos);
                      Navigator.of(context).pushReplacement(MaterialPageRoute<void>(builder: (_) => SlideshowScreen(items: list), fullscreenDialog: true));
                    },
            ),
          ),
        ]),
      ),
    );
  }
}
