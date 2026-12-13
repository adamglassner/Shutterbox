import 'dart:async';
import 'dart:io';
import 'dart:math';
import 'dart:ui' as ui;

import 'package:flutter/material.dart';
import 'package:flutter/rendering.dart';
import 'package:path_provider/path_provider.dart';

import '../app.dart';
import '../collages.dart';
import '../models.dart';
import '../theme.dart';
import '../widgets.dart';
import 'collage.dart';

/// The shape of a photo or video as you see it (after any turning).
double itemAspect(Item? i) {
  if (i == null || i.width <= 0 || i.height <= 0) return 4 / 3;
  final turned = (i.rotation ~/ 90).isOdd;
  return turned ? i.height / i.width : i.width / i.height;
}

/// Starts a collage with [items] (tidied into a grid to begin with) and opens it.
Future<void> newCollage(BuildContext context, List<Item> items) async {
  final app = AppScope.read(context);
  final usable = items.where((i) => !i.locked && !app.library.isTrashed(i)).take(CollageDoc.maxPieces).toList();
  if (items.any((i) => i.locked)) toast(context, 'Locked album items can\'t go in a collage, so they were left out.');
  final size = MediaQuery.of(context).size;
  final doc = CollageDoc(name: app.collages.newName(), aspect: size.width > size.height ? 16 / 9 : 3 / 4);
  for (final i in usable) {
    doc.add(i.id, itemAspect(i));
  }
  doc.tidy((id) => itemAspect(app.library.byIdFast(id)));
  await app.collages.put(doc);
  if (!context.mounted) return;
  await Navigator.of(context).push(MaterialPageRoute<void>(builder: (_) => CollageEditorScreen(id: doc.id)));
}

/// A small picture of a collage.
class CollagePreview extends StatelessWidget {
  const CollagePreview({super.key, required this.doc});
  final CollageDoc doc;

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    return AspectRatio(
      aspectRatio: doc.aspect,
      child: LayoutBuilder(builder: (context, c) {
        final pw = c.maxWidth, ph = c.maxHeight;
        return Container(
          color: doc.color,
          clipBehavior: Clip.hardEdge,
          decoration: const BoxDecoration(),
          child: Stack(children: [
            for (final p in doc.pieces)
              Positioned(
                left: p.x * pw,
                top: p.y * ph,
                width: max(2, p.w * pw),
                height: max(2, p.h * ph),
                child: Transform.rotate(
                  angle: p.angle * pi / 180,
                  child: Container(
                    color: doc.color,
                    padding: EdgeInsets.all(doc.border * pw),
                    child: _Thumb(item: app.library.byIdFast(p.photo)),
                  ),
                ),
              ),
          ]),
        );
      }),
    );
  }
}

class _Thumb extends StatelessWidget {
  const _Thumb({required this.item});
  final Item? item;

  @override
  Widget build(BuildContext context) {
    final i = item;
    if (i == null) return const ColoredBox(color: Color(0xFF2A2A2E));
    return RotatedBox(
      quarterTurns: (i.rotation ~/ 90) % 4,
      child: Image(image: AppScope.of(context).thumbnail(i, 256), fit: BoxFit.cover, errorBuilder: (_, __, ___) => const ColoredBox(color: Color(0xFF2A2A2E))),
    );
  }
}

/// Your collages, and a button to start a new one.
class CollagesScreen extends StatelessWidget {
  const CollagesScreen({super.key});

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    final p = Palette.of(context);
    return ListenableBuilder(
      listenable: app.collages,
      builder: (context, _) {
        final docs = app.collages.all;
        return Scaffold(
          appBar: AppBar(title: const Text('Collages')),
          floatingActionButton: FloatingActionButton.extended(onPressed: () => newCollage(context, const []), icon: const Icon(Icons.add), label: const Text('New collage')),
          body: docs.isEmpty
              ? const EmptyState(
                  icon: Icons.dashboard_customize_outlined,
                  title: 'No collages yet',
                  body: 'A collage is photos placed however you like on a page: drag them anywhere, resize them, turn them, put one on top of another. '
                      'Tap New collage, or select photos and choose Make a collage from ⋯.',
                )
              : GridView.builder(
                  padding: const EdgeInsets.fromLTRB(12, 12, 12, 96),
                  gridDelegate: const SliverGridDelegateWithMaxCrossAxisExtent(maxCrossAxisExtent: 220, mainAxisSpacing: 12, crossAxisSpacing: 12, childAspectRatio: 0.78),
                  itemCount: docs.length,
                  itemBuilder: (context, n) {
                    final d = docs[n];
                    return InkWell(
                      borderRadius: BorderRadius.circular(10),
                      onTap: () => Navigator.of(context).push(MaterialPageRoute<void>(builder: (_) => CollageEditorScreen(id: d.id))),
                      onLongPress: () => _menu(context, d),
                      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                        Expanded(
                          child: Container(
                            decoration: BoxDecoration(color: p.tile, borderRadius: BorderRadius.circular(10)),
                            clipBehavior: Clip.antiAlias,
                            alignment: Alignment.center,
                            child: CollagePreview(doc: d),
                          ),
                        ),
                        const SizedBox(height: 6),
                        Text(d.name, maxLines: 1, overflow: TextOverflow.ellipsis, style: const TextStyle(fontWeight: FontWeight.w600)),
                        Text('${d.pieces.length} ${d.pieces.length == 1 ? 'photo' : 'photos'}', style: TextStyle(fontSize: 12, color: p.text3)),
                      ]),
                    );
                  },
                ),
        );
      },
    );
  }

  static Future<void> _menu(BuildContext context, CollageDoc d) async {
    final app = AppScope.read(context);
    final v = await showModalBottomSheet<String>(
      context: context,
      showDragHandle: true,
      builder: (ctx) => SafeArea(
        child: Column(mainAxisSize: MainAxisSize.min, children: [
          ListTile(leading: const Icon(Icons.edit_outlined), title: const Text('Rename'), onTap: () => Navigator.pop(ctx, 'rename')),
          ListTile(leading: const Icon(Icons.copy_outlined), title: const Text('Make a copy'), onTap: () => Navigator.pop(ctx, 'copy')),
          ListTile(leading: const Icon(Icons.delete_outline), title: const Text('Delete'), onTap: () => Navigator.pop(ctx, 'delete')),
        ]),
      ),
    );
    if (v == null || !context.mounted) return;
    final doc = app.collages.get(d.id);
    if (doc == null) return;
    switch (v) {
      case 'rename':
        final n = await askText(context, 'Rename collage', initial: doc.name, hint: 'Name', action: 'Save');
        if (n == null || n.trim().isEmpty) return;
        doc.name = n.trim();
        await app.collages.put(doc);
      case 'copy':
        final copy = doc.copy()
          ..id = CollageDoc().id
          ..name = app.collages.newName('${doc.name} copy')
          ..created = DateTime.now();
        await app.collages.put(copy);
      case 'delete':
        if (!await confirm(context, 'Delete collage?', 'Only the collage goes; the photos in it stay where they are.', action: 'Delete', danger: true)) return;
        await app.collages.delete(d.id);
    }
  }
}

/// Arrange a collage however you like: drag a photo to move it, pinch to resize and turn it, or use its corners
/// and round handle. Tap a photo to bring it to the front; the bar at the bottom changes, moves back, straightens,
/// fills or removes it. Saved as you go; ↶ undoes.
class CollageEditorScreen extends StatefulWidget {
  const CollageEditorScreen({super.key, required this.id});
  final String id;

  @override
  State<CollageEditorScreen> createState() => CollageEditorState();
}

class CollageEditorState extends State<CollageEditorScreen> {
  late CollageDoc doc;
  final _undo = <CollageDoc>[], _redo = <CollageDoc>[];
  CollagePiece? selected;
  Timer? _save;
  final _pageKey = GlobalKey();
  double _pw = 1, _ph = 1;
  AppState? _app;

  // a gesture in progress
  CollageDoc? _before;
  double _startW = 0, _startH = 0, _startAngle = 0;

  @override
  void initState() {
    super.initState();
    _app = AppScope.read(context);
    doc = _app!.collages.get(widget.id) ?? CollageDoc(id: widget.id);
    _app!.panics.addListener(_panic);
  }

  void _panic() {
    if (mounted) Navigator.of(context).pop();
  }

  @override
  void dispose() {
    _app?.panics.removeListener(_panic);
    if (_save?.isActive == true) {
      _save!.cancel();
      _app?.collages.put(doc);
    }
    super.dispose();
  }

  /// A change you can undo, saved shortly after.
  void change(void Function() a) {
    _undo.add(doc.copy());
    if (_undo.length > 100) _undo.removeAt(0);
    _redo.clear();
    setState(a);
    _changed();
  }

  void _changed() {
    _save?.cancel();
    _save = Timer(const Duration(milliseconds: 400), () => _app?.collages.put(doc));
  }

  void undo() {
    if (_undo.isEmpty) return;
    _redo.add(doc.copy());
    setState(() {
      doc = _undo.removeLast();
      selected = null;
    });
    _changed();
  }

  void redo() {
    if (_redo.isEmpty) return;
    _undo.add(doc.copy());
    setState(() {
      doc = _redo.removeLast();
      selected = null;
    });
    _changed();
  }

  Item? _item(String id) => _app!.library.byIdFast(id);

  void select(CollagePiece? p) => setState(() {
        selected = p;
        if (p != null && doc.pieces.last != p) doc.toFront(p);
      });

  // ------------------------------------------------------------------ gestures on a photo

  void _gestureStart(CollagePiece p) {
    _before = doc.copy();
    if (selected != p) select(p);
    _startW = p.w;
    _startH = p.h;
    _startAngle = p.angle;
  }

  void _gestureUpdate(CollagePiece p, ScaleUpdateDetails d) {
    setState(() {
      final cx = p.x + p.w / 2 + d.focalPointDelta.dx / _pw, cy = p.y + p.h / 2 + d.focalPointDelta.dy / _ph;
      if (d.pointerCount > 1) {
        final k = max(d.scale, CollageDoc.minSize / max(0.001, _startW));
        p.w = _startW * k;
        p.h = _startH * k;
        var a = _startAngle + d.rotation * 180 / pi;
        if (a.abs() < 4) a = 0; // snaps straight
        p.angle = a;
      }
      p.x = cx - p.w / 2;
      p.y = cy - p.h / 2;
      doc.clamp(p);
    });
  }

  void _gestureEnd() {
    final b = _before;
    _before = null;
    if (b == null) return;
    _undo.add(b);
    _redo.clear();
    _changed();
  }

  Offset _toPage(Offset global) {
    final box = _pageKey.currentContext?.findRenderObject() as RenderBox?;
    return box == null ? global : box.globalToLocal(global);
  }

  static Offset _rot(Offset v, double degrees) {
    final r = degrees * pi / 180, c = cos(r), s = sin(r);
    return Offset(v.dx * c - v.dy * s, v.dx * s + v.dy * c);
  }

  /// Corner handle: the opposite corner stays put; the photo keeps its shape.
  void _resizeFrom(CollagePiece p, int sx, int sy, Offset global) {
    final w = _startW * _pw, h = _startH * _ph;
    final c = Offset((_beforePiece!.x + _beforePiece!.w / 2) * _pw, (_beforePiece!.y + _beforePiece!.h / 2) * _ph);
    final anchor = c + _rot(Offset(-sx * w / 2, -sy * h / 2), p.angle);
    final diag = Offset(sx * w, sy * h);
    final d = _rot(_toPage(global) - anchor, -p.angle);
    var k = (d.dx * diag.dx + d.dy * diag.dy) / (diag.dx * diag.dx + diag.dy * diag.dy);
    k = max(k, CollageDoc.minSize * _pw / max(1, w));
    final nw = w * k, nh = h * k;
    final nc = anchor + _rot(Offset(sx * nw / 2, sy * nh / 2), p.angle);
    setState(() {
      p.w = nw / _pw;
      p.h = nh / _ph;
      p.x = (nc.dx - nw / 2) / _pw;
      p.y = (nc.dy - nh / 2) / _ph;
      doc.clamp(p);
    });
  }

  CollagePiece? _beforePiece;

  void _turnTo(CollagePiece p, Offset global) {
    final c = Offset((p.x + p.w / 2) * _pw, (p.y + p.h / 2) * _ph);
    final v = _toPage(global) - c;
    var a = atan2(v.dy, v.dx) * 180 / pi + 90;
    if (a > 180) a -= 360;
    if (a.abs() < 4) a = 0;
    setState(() => p.angle = a.clamp(-45.0, 45.0));
  }

  // ------------------------------------------------------------------ toolbar actions

  List<Item> get _choosable {
    final lib = _app!.library;
    return lib.visible.where((i) => !i.locked).toList()..sort((a, b) => b.taken.compareTo(a.taken));
  }

  Future<void> _add() async {
    if (doc.pieces.length >= CollageDoc.maxPieces) return toast(context, 'A collage can have up to ${CollageDoc.maxPieces} photos.');
    final picked = await pickPhoto(context, _choosable, title: 'Add a photo to the collage');
    if (picked == null || !mounted) return;
    CollagePiece? added;
    change(() => added = doc.add(picked.id, itemAspect(picked)));
    setState(() => selected = added);
  }

  Future<void> _changePhoto(CollagePiece p) async {
    final picked = await pickPhoto(context, _choosable, current: _item(p.photo));
    if (picked == null || !mounted) return;
    change(() {
      final cx = p.x + p.w / 2, cy = p.y + p.h / 2;
      p.photo = picked.id;
      p.h = doc.heightFor(p.w, itemAspect(picked));
      p.x = cx - p.w / 2;
      p.y = cy - p.h / 2;
      doc.clamp(p);
    });
  }

  void tidy() => change(() => doc.tidy((id) => itemAspect(_item(id))));

  void _fill(CollagePiece p) => change(() {
        final a = itemAspect(_item(p.photo));
        final w = min(1.0, a / doc.aspect), h = doc.heightFor(w, a);
        p
          ..w = w
          ..h = h
          ..x = (1 - w) / 2
          ..y = (1 - h) / 2
          ..angle = 0;
      });

  void remove(CollagePiece p) {
    change(() => doc.pieces.remove(p));
    setState(() => selected = null);
  }

  Future<void> _shape() async {
    final v = await showModalBottomSheet<double>(
      context: context,
      showDragHandle: true,
      builder: (ctx) => SafeArea(
        child: Column(mainAxisSize: MainAxisSize.min, children: [
          for (final (name, a) in CollageDoc.shapes)
            ListTile(title: Text(name), trailing: (doc.aspect - a).abs() < 0.01 ? const Icon(Icons.check) : null, onTap: () => Navigator.pop(ctx, a)),
        ]),
      ),
    );
    if (v == null || !mounted) return;
    change(() {
      final old = doc.aspect;
      doc.aspect = v;
      for (final p in doc.pieces) {
        p.h = p.h * v / old;
        doc.clamp(p);
      }
    });
  }

  Future<void> _background() async {
    final v = await showModalBottomSheet<(String?, double?)>(
      context: context,
      showDragHandle: true,
      builder: (ctx) => SafeArea(
        child: Padding(
          padding: const EdgeInsets.fromLTRB(16, 0, 16, 16),
          child: Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.start, children: [
            const Text('Background'),
            const SizedBox(height: 10),
            Wrap(spacing: 10, runSpacing: 10, children: [
              for (final (name, hex) in CollageDoc.backgrounds)
                Tooltip(
                  message: name,
                  child: InkWell(
                    onTap: () => Navigator.pop(ctx, (hex, null)),
                    child: Container(
                      width: 40,
                      height: 40,
                      decoration: BoxDecoration(
                        color: CollageDoc.parseColor(hex),
                        shape: BoxShape.circle,
                        border: Border.all(color: doc.background.toUpperCase() == hex ? Theme.of(ctx).colorScheme.primary : Colors.grey, width: doc.background.toUpperCase() == hex ? 3 : 1),
                      ),
                    ),
                  ),
                ),
            ]),
            const SizedBox(height: 16),
            const Text('Gaps around photos'),
            const SizedBox(height: 8),
            Wrap(spacing: 8, children: [
              for (final (name, g) in [('None', 0.0), ('Thin', 0.006), ('Wide', 0.014)])
                ChoiceChip(label: Text(name), selected: (doc.border - g).abs() < 0.0001, onSelected: (_) => Navigator.pop(ctx, (null, g))),
            ]),
          ]),
        ),
      ),
    );
    if (v == null || !mounted) return;
    change(() {
      if (v.$1 != null) doc.background = v.$1!;
      if (v.$2 != null) doc.border = v.$2!;
    });
  }

  Future<void> _rename() async {
    final n = await askText(context, 'Rename collage', initial: doc.name, hint: 'Name', action: 'Save');
    if (n == null || n.trim().isEmpty || !mounted) return;
    change(() => doc.name = n.trim());
  }

  /// The collage as PNG bytes about [width] pixels wide.
  Future<List<int>?> picture({double width = 2400}) async {
    final sel = selected;
    setState(() => selected = null);
    await WidgetsBinding.instance.endOfFrame;
    try {
      final boundary = _pageKey.currentContext?.findRenderObject() as RenderRepaintBoundary?;
      if (boundary == null) return null;
      final img = await boundary.toImage(pixelRatio: width / _pw);
      final data = await img.toByteData(format: ui.ImageByteFormat.png);
      return data?.buffer.asUint8List();
    } finally {
      if (mounted) setState(() => selected = sel);
    }
  }

  Future<void> _saveAsPicture() async {
    final bytes = await picture();
    if (bytes == null || !mounted) return;
    final dir = await getTemporaryDirectory();
    final name = '${doc.name.replaceAll(RegExp(r'[^\w\- ]'), '_')} ${DateTime.now().millisecondsSinceEpoch ~/ 1000}.png';
    final f = File('${dir.path}/$name');
    await f.writeAsBytes(bytes);
    final ok = await _app!.source.addToGallery(f, name, 'Pictures/ShutterHawk', taken: DateTime.now());
    try {
      await f.delete();
    } catch (_) {}
    if (!mounted) return;
    toast(context, ok ? 'Saved to Pictures/ShutterHawk.' : 'The picture couldn\'t be saved.');
    if (ok) unawaited(_app!.library.scan());
  }

  Future<void> _delete() async {
    if (!await confirm(context, 'Delete this collage?', 'Only the collage goes; the photos in it stay where they are.', action: 'Delete', danger: true)) return;
    _save?.cancel();
    await _app!.collages.delete(doc.id);
    if (mounted) Navigator.of(context).pop();
  }

  // ------------------------------------------------------------------ drawing

  @override
  Widget build(BuildContext context) {
    final p = Palette.of(context);
    final sel = selected;
    return Scaffold(
      backgroundColor: const Color(0xFF0E0E10),
      appBar: AppBar(
        title: GestureDetector(onTap: _rename, child: Text(doc.name, overflow: TextOverflow.ellipsis)),
        actions: [
          IconButton(tooltip: 'Undo', icon: const Icon(Icons.undo), onPressed: _undo.isEmpty ? null : undo),
          IconButton(tooltip: 'Redo', icon: const Icon(Icons.redo), onPressed: _redo.isEmpty ? null : redo),
          IconButton(tooltip: 'Add photos', icon: const Icon(Icons.add_photo_alternate_outlined), onPressed: _add),
          PopupMenuButton<String>(
            onSelected: (v) {
              switch (v) {
                case 'tidy':
                  tidy();
                case 'shape':
                  _shape();
                case 'bg':
                  _background();
                case 'save':
                  _saveAsPicture();
                case 'rename':
                  _rename();
                case 'delete':
                  _delete();
              }
            },
            itemBuilder: (_) => const [
              PopupMenuItem(value: 'tidy', child: ListTile(leading: Icon(Icons.grid_view), title: Text('Tidy up'))),
              PopupMenuItem(value: 'shape', child: ListTile(leading: Icon(Icons.aspect_ratio), title: Text('Page shape'))),
              PopupMenuItem(value: 'bg', child: ListTile(leading: Icon(Icons.palette_outlined), title: Text('Background and gaps'))),
              PopupMenuItem(value: 'save', child: ListTile(leading: Icon(Icons.download_outlined), title: Text('Save as picture'))),
              PopupMenuItem(value: 'rename', child: ListTile(leading: Icon(Icons.edit_outlined), title: Text('Rename'))),
              PopupMenuItem(value: 'delete', child: ListTile(leading: Icon(Icons.delete_outline), title: Text('Delete collage'))),
            ],
          ),
        ],
      ),
      bottomNavigationBar: SafeArea(
        child: Container(
          color: p.panel,
          padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 6),
          child: sel == null
              ? Padding(
                  padding: const EdgeInsets.all(10),
                  child: Text(
                    doc.pieces.isEmpty ? 'Tap + to add photos.' : 'Drag a photo to move it. Pinch to resize and turn it, or use its corners. Tap one to bring it to the front.',
                    textAlign: TextAlign.center,
                    style: TextStyle(color: p.text2),
                  ),
                )
              : Row(mainAxisAlignment: MainAxisAlignment.spaceEvenly, children: [
                  _tool(Icons.swap_horiz, 'Change', () => _changePhoto(sel)),
                  _tool(Icons.flip_to_back, 'Send back', () => change(() => doc.toBack(sel))),
                  if (sel.angle.abs() > 0.01) _tool(Icons.straighten, 'Straighten', () => change(() => sel.angle = 0)),
                  _tool(Icons.fit_screen, 'Fill', () => _fill(sel)),
                  _tool(Icons.delete_outline, 'Remove', () => remove(sel)),
                  _tool(Icons.check, 'Done', () => select(null)),
                ]),
        ),
      ),
      body: LayoutBuilder(builder: (context, c) {
        const margin = 20.0;
        var w = c.maxWidth - 2 * margin, h = c.maxHeight - 2 * margin;
        if (w / h > doc.aspect) {
          w = h * doc.aspect;
        } else {
          h = w / doc.aspect;
        }
        _pw = max(10, w);
        _ph = max(10, h);
        final ox = (c.maxWidth - _pw) / 2, oy = (c.maxHeight - _ph) / 2;
        return GestureDetector(
          behavior: HitTestBehavior.opaque,
          onTap: () => select(null),
          child: Stack(clipBehavior: Clip.none, children: [
            Positioned(
              left: ox,
              top: oy,
              width: _pw,
              height: _ph,
              child: RepaintBoundary(
                key: _pageKey,
                child: Container(
                  color: doc.color,
                  clipBehavior: Clip.hardEdge,
                  decoration: const BoxDecoration(),
                  child: Stack(clipBehavior: Clip.hardEdge, children: [for (final piece in doc.pieces) _piece(piece)]),
                ),
              ),
            ),
            if (sel != null && doc.pieces.contains(sel)) ..._handles(sel, ox, oy),
          ]),
        );
      }),
    );
  }

  Widget _tool(IconData icon, String label, VoidCallback onTap) => InkWell(
        onTap: onTap,
        borderRadius: BorderRadius.circular(8),
        child: Padding(
          padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 4),
          child: Column(mainAxisSize: MainAxisSize.min, children: [Icon(icon), const SizedBox(height: 2), Text(label, style: const TextStyle(fontSize: 11.5))]),
        ),
      );

  Widget _piece(CollagePiece piece) {
    final item = _item(piece.photo);
    return Positioned(
      key: ObjectKey(piece),
      left: piece.x * _pw,
      top: piece.y * _ph,
      width: max(4, piece.w * _pw),
      height: max(4, piece.h * _ph),
      child: Transform.rotate(
        angle: piece.angle * pi / 180,
        child: GestureDetector(
          onTap: () => select(piece),
          onScaleStart: (_) => _gestureStart(piece),
          onScaleUpdate: (d) => _gestureUpdate(piece, d),
          onScaleEnd: (_) => _gestureEnd(),
          child: Container(
            decoration: BoxDecoration(color: doc.color, boxShadow: const [BoxShadow(blurRadius: 10, color: Color(0x59000000), offset: Offset(0, 2))]),
            padding: EdgeInsets.all(doc.border * _pw),
            child: item == null
                ? const ColoredBox(color: Color(0xFF2A2A2E), child: Center(child: Icon(Icons.image_not_supported_outlined, color: Colors.white54)))
                : CollageTile(key: ValueKey('t:${piece.photo}'), item: item),
          ),
        ),
      ),
    );
  }

  List<Widget> _handles(CollagePiece p, double ox, double oy) {
    final w = p.w * _pw, h = p.h * _ph;
    final c = Offset(ox + (p.x + p.w / 2) * _pw, oy + (p.y + p.h / 2) * _ph);
    final accent = Theme.of(context).colorScheme.primary;
    final out = <Widget>[];
    for (final (sx, sy) in const [(-1, -1), (1, -1), (1, 1), (-1, 1)]) {
      final pt = c + _rot(Offset(sx * w / 2, sy * h / 2), p.angle);
      out.add(Positioned(
        left: pt.dx - 18,
        top: pt.dy - 18,
        width: 36,
        height: 36,
        child: GestureDetector(
          behavior: HitTestBehavior.opaque,
          onPanStart: (_) {
            _before = doc.copy();
            _beforePiece = p.copy();
            _startW = p.w;
            _startH = p.h;
          },
          onPanUpdate: (d) => _resizeFrom(p, sx, sy, d.globalPosition),
          onPanEnd: (_) => _gestureEnd(),
          child: Center(
            child: Container(width: 18, height: 18, decoration: BoxDecoration(color: Colors.white, shape: BoxShape.circle, border: Border.all(color: accent, width: 3))),
          ),
        ),
      ));
    }
    final up = c + _rot(Offset(0, -h / 2 - 34), p.angle);
    out.add(Positioned(
      left: up.dx - 20,
      top: up.dy - 20,
      width: 40,
      height: 40,
      child: GestureDetector(
        behavior: HitTestBehavior.opaque,
        onPanStart: (_) => _before = doc.copy(),
        onPanUpdate: (d) => _turnTo(p, d.globalPosition),
        onPanEnd: (_) => _gestureEnd(),
        child: Center(
          child: Container(
            width: 24,
            height: 24,
            decoration: BoxDecoration(color: accent, shape: BoxShape.circle, border: Border.all(color: Colors.white, width: 2)),
            child: const Icon(Icons.rotate_right, size: 14, color: Colors.white),
          ),
        ),
      ),
    ));
    return out;
  }
}
