import 'dart:convert';
import 'dart:io';

import 'package:flutter/material.dart';
import 'package:video_player/video_player.dart';

import '../app.dart';
import '../models.dart';

/// An even layout for up to 10 photos (rows, or columns, of cells): what Tidy up arranges a collage into.
/// The same model as the Windows app's (Library/Collage.cs).
class CollageShape {
  CollageShape({required this.columns, required this.lines, required this.cells});

  static const max = 10;
  static const minShare = 0.12;

  /// True when the lines are columns (side by side) on a wide screen.
  bool columns;
  final List<double> lines;
  final List<List<double>> cells;

  static const _defaults = [
    [1], [2], [1, 2], [2, 2], [2, 3], //
    [3, 3], [3, 4], [4, 4], [3, 3, 3], [3, 4, 3],
  ];

  int get count => cells.fold(0, (a, c) => a + c.length);

  factory CollageShape.standard(int count) {
    final n = count.clamp(1, max);
    final l = _defaults[n - 1];
    return CollageShape(columns: n == 3, lines: [for (final _ in l) 1.0], cells: [for (final k in l) List.filled(k, 1.0)]);
  }

  /// Whether the lines run across as rows here (a tall screen swaps rows and columns).
  bool rowsOn(double width, double height) => columns == (height > width);

  /// The cells, in order, as fractions (0 to 1) of a [width] by [height] area.
  List<Rect> rects(double width, double height) {
    final rows = rowsOn(width, height);
    final out = <Rect>[];
    final lineTotal = lines.fold(0.0, (a, b) => a + b);
    var at = 0.0;
    for (var l = 0; l < lines.length; l++) {
      final size = lines[l] / lineTotal, total = cells[l].fold(0.0, (a, b) => a + b);
      var along = 0.0;
      for (final w in cells[l]) {
        final share = w / total;
        out.add(rows ? Rect.fromLTWH(along, at, share, size) : Rect.fromLTWH(at, along, size, share));
        along += share;
      }
      at += size;
    }
    return out;
  }

  void moveLineBorder(int line, double delta) => _move(lines, line, delta);
  void moveCellBorder(int line, int cell, double delta) => _move(cells[line], cell, delta);

  static void _move(List<double> sizes, int i, double delta) {
    if (i < 0 || i + 1 >= sizes.length) return;
    final total = sizes.fold(0.0, (a, b) => a + b);
    final pair = (sizes[i] + sizes[i + 1]) / total;
    final a = (sizes[i] / total + delta).clamp(minShare, pair - minShare);
    for (var k = 0; k < sizes.length; k++) {
      sizes[k] /= total;
    }
    sizes[i] = a;
    sizes[i + 1] = pair - a;
  }

  /// The same JSON as the Windows app's settings.
  String save() => jsonEncode({'Columns': columns, 'Lines': lines, 'Cells': cells});

  static CollageShape load(String? json, int count) {
    try {
      final j = jsonDecode(json ?? '') as Map<String, dynamic>;
      final s = CollageShape(
        columns: j['Columns'] == true,
        lines: [for (final v in j['Lines'] as List) (v as num).toDouble()],
        cells: [for (final c in j['Cells'] as List) [for (final v in c as List) (v as num).toDouble()]],
      );
      final bad = s.count != count.clamp(1, max) || s.lines.length != s.cells.length || s.cells.any((c) => c.isEmpty) || [...s.lines, ...s.cells.expand((c) => c)].any((v) => v.isNaN || v <= 0);
      return bad ? CollageShape.standard(count) : s;
    } catch (_) {
      return CollageShape.standard(count);
    }
  }
}

/// One photo (cropped to fill) or a muted, looping video.
class CollageTile extends StatefulWidget {
  const CollageTile({super.key, required this.item});
  final Item item;

  @override
  State<CollageTile> createState() => _CollageTileState();
}

class _CollageTileState extends State<CollageTile> {
  VideoPlayerController? _c;

  @override
  void initState() {
    super.initState();
    if (widget.item.isVideo && !widget.item.locked) _startVideo();
  }

  Future<void> _startVideo() async {
    try {
      final File? f = await AppScope.read(context).source.file(widget.item);
      if (f == null || !mounted) return;
      final c = VideoPlayerController.file(f);
      await c.initialize();
      if (!mounted) {
        await c.dispose();
        return;
      }
      await c.setVolume(0);
      await c.setLooping(true);
      await c.play();
      setState(() => _c = c);
    } catch (_) {}
  }

  @override
  void dispose() {
    _c?.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    final i = widget.item;
    final c = _c;
    Widget picture;
    if (c != null && c.value.isInitialized) {
      picture = FittedBox(fit: BoxFit.cover, clipBehavior: Clip.hardEdge, child: SizedBox(width: c.value.size.width, height: c.value.size.height, child: VideoPlayer(c)));
    } else {
      picture = Image(image: app.thumbnail(i, 1024), fit: BoxFit.cover, gaplessPlayback: true, errorBuilder: (_, __, ___) => const ColoredBox(color: Color(0xFF1C1C1E)));
    }
    return Stack(fit: StackFit.expand, children: [
      const ColoredBox(color: Color(0xFF1C1C1E)),
      RotatedBox(quarterTurns: (i.rotation ~/ 90) % 4, child: picture),
      if (i.isVideo && c == null) const Center(child: Icon(Icons.play_circle_outline, color: Colors.white70, size: 34)),
    ]);
  }
}

/// Pick one of [items] (thumbnails in a grid). Null if you change your mind.
Future<Item?> pickPhoto(BuildContext context, List<Item> items, {Item? current, String title = 'Show a different photo here'}) {
  final app = AppScope.read(context);
  return showModalBottomSheet<Item>(
    context: context,
    isScrollControlled: true,
    showDragHandle: true,
    builder: (ctx) => SizedBox(
      height: MediaQuery.of(ctx).size.height * 0.8,
      child: Column(children: [
        Padding(padding: const EdgeInsets.fromLTRB(16, 0, 16, 8), child: Text(title, style: Theme.of(ctx).textTheme.titleMedium)),
        Expanded(
          child: GridView.builder(
            padding: const EdgeInsets.all(8),
            gridDelegate: const SliverGridDelegateWithMaxCrossAxisExtent(maxCrossAxisExtent: 110, mainAxisSpacing: 4, crossAxisSpacing: 4),
            itemCount: items.length,
            itemBuilder: (_, n) {
              final i = items[n];
              return GestureDetector(
                onTap: () => Navigator.pop(ctx, i),
                child: Stack(fit: StackFit.expand, children: [
                  RotatedBox(quarterTurns: (i.rotation ~/ 90) % 4, child: Image(image: app.thumbnail(i, 256), fit: BoxFit.cover, errorBuilder: (_, __, ___) => const ColoredBox(color: Color(0xFF1C1C1E)))),
                  if (i.isVideo) const Center(child: Icon(Icons.play_circle_outline, color: Colors.white)),
                  if (identical(i, current)) DecoratedBox(decoration: BoxDecoration(border: Border.all(color: Theme.of(ctx).colorScheme.primary, width: 3))),
                ]),
              );
            },
          ),
        ),
      ]),
    ),
  );
}
