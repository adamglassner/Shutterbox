import 'dart:convert';
import 'dart:io';
import 'dart:math';

import 'package:flutter/foundation.dart';
import 'package:flutter/material.dart';

import 'screens/collage.dart';

/// One photo or video on a collage: where it is and how big, as fractions of the page.
class CollagePiece {
  CollagePiece({required this.photo, this.x = 0, this.y = 0, this.w = 0.3, this.h = 0.3, this.angle = 0});
  String photo;
  double x, y, w, h;

  /// Turned a little, in degrees (−45 to 45).
  double angle;

  CollagePiece copy() => CollagePiece(photo: photo, x: x, y: y, w: w, h: h, angle: angle);

  Map<String, dynamic> toJson() => {'Photo': photo, 'X': x, 'Y': y, 'W': w, 'H': h, 'Angle': angle};
  factory CollagePiece.fromJson(Map<String, dynamic> j) => CollagePiece(
        photo: '${j['Photo']}',
        x: (j['X'] as num?)?.toDouble() ?? 0,
        y: (j['Y'] as num?)?.toDouble() ?? 0,
        w: (j['W'] as num?)?.toDouble() ?? 0.3,
        h: (j['H'] as num?)?.toDouble() ?? 0.3,
        angle: (j['Angle'] as num?)?.toDouble() ?? 0,
      );
}

/// A collage: photos placed freely on a page. Drawn in order, so the last is on top. The same layout as the
/// Windows app's (Library/CollageDoc.cs).
class CollageDoc {
  CollageDoc({String? id, this.name = 'Collage', DateTime? created, DateTime? modified, this.aspect = 9 / 16, this.background = '#161618', this.border = 0.006, List<CollagePiece>? pieces})
      : id = id ?? _newId(),
        created = created ?? DateTime.now(),
        modified = modified ?? DateTime.now(),
        pieces = pieces ?? [];

  static const maxPieces = 30;
  static const minSize = 0.04;

  String id;
  String name;
  DateTime created, modified;

  /// The page's width divided by its height.
  double aspect;

  /// The page's colour, as #RRGGBB.
  String background;

  /// A gap of the page's colour around each photo, as a fraction of the page's width.
  double border;
  final List<CollagePiece> pieces;

  static const shapes = [('Wide (16:9)', 16 / 9), ('Standard (4:3)', 4 / 3), ('Square', 1.0), ('Portrait (3:4)', 3 / 4), ('Tall (9:16)', 9 / 16)];
  static const backgrounds = [
    ('Black', '#000000'), ('Charcoal', '#161618'), ('Slate', '#2B3440'), ('White', '#FFFFFF'), //
    ('Cream', '#F4EEDF'), ('Blush', '#F2D8D5'), ('Sage', '#D3DDCB'),
  ];

  Color get color => parseColor(background);

  static Color parseColor(String hex) {
    final h = hex.replaceFirst('#', '');
    final v = int.tryParse(h.length == 6 ? 'FF$h' : h, radix: 16);
    return Color(v ?? 0xFF000000);
  }

  CollageDoc copy() => CollageDoc(id: id, name: name, created: created, modified: modified, aspect: aspect, background: background, border: border, pieces: [for (final p in pieces) p.copy()]);

  Map<String, dynamic> toJson() => {
        'Id': id,
        'Name': name,
        'Created': created.toIso8601String(),
        'Modified': modified.toIso8601String(),
        'Aspect': aspect,
        'Background': background,
        'Border': border,
        'Pieces': [for (final p in pieces) p.toJson()],
      };

  factory CollageDoc.fromJson(Map<String, dynamic> j) => CollageDoc(
        id: '${j['Id']}',
        name: j['Name'] as String? ?? 'Collage',
        created: DateTime.tryParse('${j['Created']}'),
        modified: DateTime.tryParse('${j['Modified']}'),
        aspect: (j['Aspect'] as num?)?.toDouble() ?? 9 / 16,
        background: j['Background'] as String? ?? '#161618',
        border: (j['Border'] as num?)?.toDouble() ?? 0.006,
        pieces: [for (final p in j['Pieces'] as List? ?? const []) CollagePiece.fromJson(p as Map<String, dynamic>)],
      );

  /// A piece's height for width [w] on this page, keeping the photo's shape.
  double heightFor(double w, double photoAspect) => w * aspect / max(0.05, photoAspect);

  /// Adds a photo near the middle, a little offset from the last one, on top.
  CollagePiece add(String photoId, double photoAspect) {
    var w = min(0.6, 0.55 * min(1.0, photoAspect / aspect) + 0.12);
    var h = heightFor(w, photoAspect);
    if (h > 0.45) {
      h = 0.45;
      w = h * photoAspect / aspect;
    }
    final n = pieces.length;
    final p = CollagePiece(
      photo: photoId,
      x: (0.5 - w / 2 + (n % 5 - 2) * 0.05).clamp(0.0, max(0.0, 1 - w)),
      y: (0.5 - h / 2 + (n % 3 - 1) * 0.06).clamp(0.0, max(0.0, 1 - h)),
      w: w,
      h: h,
    );
    pieces.add(p);
    return p;
  }

  /// An even grid, each photo as big as fits in its cell, straight again.
  void tidy(double Function(String photo) aspectOf) {
    final n = pieces.length;
    if (n == 0) return;
    List<Rect> cells;
    if (n <= CollageShape.max) {
      cells = CollageShape.standard(n).rects(aspect, 1);
    } else {
      final cols = sqrt(n * aspect).ceil(), rows = (n / cols).ceil();
      cells = [for (var i = 0; i < n; i++) Rect.fromLTWH((i % cols) / cols, (i ~/ cols) / rows, 1 / cols, 1 / rows)];
    }
    const margin = 0.02;
    for (var i = 0; i < n; i++) {
      final c = cells[i], p = pieces[i];
      final a = aspectOf(p.photo);
      final cw = max(0.02, c.width - margin / aspect), ch = max(0.02, c.height - margin);
      final w = min(cw, ch * a / aspect), h = heightFor(w, a);
      p
        ..w = w
        ..h = h
        ..x = c.left + (c.width - w) / 2
        ..y = c.top + (c.height - h) / 2
        ..angle = 0;
    }
  }

  void toFront(CollagePiece p) {
    if (pieces.remove(p)) pieces.add(p);
  }

  void toBack(CollagePiece p) {
    if (pieces.remove(p)) pieces.insert(0, p);
  }

  /// Keeps part of every piece on the page, and sizes sensible.
  void clamp(CollagePiece p) {
    p.w = p.w.clamp(minSize, 3.0);
    p.h = p.h.clamp(minSize, 3.0);
    p.x = p.x.clamp(-p.w + 0.05, 0.95);
    p.y = p.y.clamp(-p.h + 0.05, 0.95);
    p.angle = p.angle.clamp(-45.0, 45.0);
  }
}

String _newId() {
  final r = Random.secure();
  return List.generate(12, (_) => '0123456789abcdef'[r.nextInt(16)]).join();
}

/// Your collages, saved as you change them (collages.json, the same layout as on Windows).
class CollageStore extends ChangeNotifier {
  CollageStore({this.file});
  final File? file;
  final _docs = <CollageDoc>[];

  List<CollageDoc> get all => [..._docs]..sort((a, b) => b.modified.compareTo(a.modified));

  Future<void> load() async {
    final f = file;
    if (f == null || !await f.exists()) return;
    try {
      _docs
        ..clear()
        ..addAll([for (final d in jsonDecode(await f.readAsString()) as List) CollageDoc.fromJson(d as Map<String, dynamic>)]);
    } catch (_) {}
  }

  Future<void> _save() async {
    final f = file;
    if (f == null) return;
    try {
      final tmp = File('${f.path}.tmp');
      await tmp.writeAsString(jsonEncode([for (final d in _docs) d.toJson()]));
      await tmp.rename(f.path);
    } catch (_) {}
  }

  CollageDoc? get(String id) => _docs.where((d) => d.id == id).firstOrNull?.copy();

  /// Saves a copy of [doc] (new or changed).
  Future<void> put(CollageDoc doc) async {
    doc.modified = DateTime.now();
    final copy = doc.copy();
    final i = _docs.indexWhere((d) => d.id == doc.id);
    if (i >= 0) {
      _docs[i] = copy;
    } else {
      _docs.add(copy);
    }
    notifyListeners();
    await _save();
  }

  Future<void> delete(String id) async {
    _docs.removeWhere((d) => d.id == id);
    notifyListeners();
    await _save();
  }

  String newName([String start = 'Collage']) {
    if (_docs.every((d) => d.name != start)) return start;
    for (var i = 2;; i++) {
      if (_docs.every((d) => d.name != '$start $i')) return '$start $i';
    }
  }
}
