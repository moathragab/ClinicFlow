import 'dart:math' as math;
import 'dart:ui';
import 'package:material_ui/material_ui.dart';

/// Matches docs/design/DESIGN_SYSTEM.md 3-Phase 30s Living Color Cycle.
class LivingColors {
  final Color bg1;
  final Color bg2;
  final Color bg3;
  final Color c1;
  final Color c2;
  final Color cw;
  final Color tMain;
  final Color tMuted;
  final Color tSubtle;
  final Color glassTint;

  const LivingColors({
    required this.bg1,
    required this.bg2,
    required this.bg3,
    required this.c1,
    required this.c2,
    required this.cw,
    required this.tMain,
    required this.tMuted,
    required this.tSubtle,
    required this.glassTint,
  });

  static LivingColors fromT(double t) {
    return LivingColors(
      bg1: _seq(t, const Color(0xFF061311), const Color(0xFF060F1E), const Color(0xFF14100E)),
      bg2: _seq(t, const Color(0xFF0D2621), const Color(0xFF0C213D), const Color(0xFF241B16)),
      bg3: _seq(t, const Color(0xFF08181A), const Color(0xFF0A172B), const Color(0xFF181312)),
      c1: _seq(t, const Color(0xFF2DD4BF), const Color(0xFF38BDF8), const Color(0xFFE6B88A)),
      c2: _seq(t, const Color(0xFF34D399), const Color(0xFF818CF8), const Color(0xFF6EE7B7)),
      cw: _seq(t, const Color(0xFFFCD34D), const Color(0xFFFDBA74), const Color(0xFFF4A261)),
      tMain: _seq(t, const Color(0xFFEFF7F4), const Color(0xFFEFF5FC), const Color(0xFFFAF3EC)),
      tMuted: _seq(t, const Color(0xFF9CC0B6), const Color(0xFF9CB6D4), const Color(0xFFCBB7A6)),
      tSubtle: _seq(t, const Color(0xFF678B81), const Color(0xFF6682A3), const Color(0xFF948070)),
      glassTint: _seq(t, const Color(0xFF091B17), const Color(0xFF091628), const Color(0xFF1F1814)),
    );
  }

  static Color _seq(double t, Color sage, Color ocean, Color espresso) {
    final v = t % 1.0;
    if (v < 1 / 3) {
      return Color.lerp(sage, ocean, Curves.easeInOut.transform(v * 3))!;
    } else if (v < 2 / 3) {
      return Color.lerp(ocean, espresso, Curves.easeInOut.transform((v - 1 / 3) * 3))!;
    } else {
      return Color.lerp(espresso, sage, Curves.easeInOut.transform((v - 2 / 3) * 3))!;
    }
  }
}

class LivingPaletteController extends ChangeNotifier {
  final AnimationController animation;
  int _lastBucket = -1;

  LivingPaletteController(TickerProvider vsync)
      : animation = AnimationController(vsync: vsync, duration: const Duration(seconds: 30))..repeat() {
    animation.addListener(_onTick);
  }

  void _onTick() {
    // 250 steps over 30s (~8.3 fps) keeps the slow gradient smooth while slashing root rebuilds by ~85%
    final bucket = (animation.value * 250).floor();
    if (bucket != _lastBucket) {
      _lastBucket = bucket;
      notifyListeners();
    }
  }

  LivingColors get colors => LivingColors.fromT(animation.value);

  @override
  void dispose() {
    animation.removeListener(_onTick);
    animation.dispose();
    super.dispose();
  }
}

class LivingPaletteScope extends InheritedNotifier<LivingPaletteController> {
  const LivingPaletteScope({
    super.key,
    required LivingPaletteController controller,
    required super.child,
  }) : super(notifier: controller);

  static LivingColors of(BuildContext context) {
    final scope = context.dependOnInheritedWidgetOfExactType<LivingPaletteScope>();
    assert(scope != null, 'LivingPaletteScope not found in widget tree');
    return scope!.notifier!.colors;
  }
}

class LivingBackground extends StatelessWidget {
  final Widget child;
  const LivingBackground({super.key, required this.child});

  @override
  Widget build(BuildContext context) {
    final c = LivingPaletteScope.of(context);
    return DecoratedBox(
      decoration: BoxDecoration(
        gradient: LinearGradient(
          begin: Alignment.topLeft,
          end: Alignment.bottomRight,
          colors: [c.bg1, c.bg2, c.bg3],
        ),
      ),
      child: Stack(
        children: [
          Positioned(
            top: -80,
            left: -70,
            child: _AuroraOrb(color: c.c1.withValues(alpha: 0.16), size: 260),
          ),
          Positioned(
            bottom: 80,
            right: -60,
            child: _AuroraOrb(color: c.cw.withValues(alpha: 0.13), size: 230),
          ),
          child,
        ],
      ),
    );
  }
}

class _AuroraOrb extends StatelessWidget {
  final Color color;
  final double size;
  const _AuroraOrb({required this.color, required this.size});

  @override
  Widget build(BuildContext context) {
    return IgnorePointer(
      child: Container(
        width: size,
        height: size,
        decoration: BoxDecoration(
          shape: BoxShape.circle,
          gradient: RadialGradient(colors: [color, color.withValues(alpha: 0)]),
        ),
      ),
    );
  }
}

class BentoGlassCard extends StatefulWidget {
  final Widget child;
  final EdgeInsetsGeometry padding;
  final bool highlightBorder;
  final VoidCallback? onTap;

  const BentoGlassCard({
    super.key,
    required this.child,
    this.padding = const EdgeInsets.all(16),
    this.highlightBorder = false,
    this.onTap,
  });

  @override
  State<BentoGlassCard> createState() => _BentoGlassCardState();
}

class _BentoGlassCardState extends State<BentoGlassCard> {
  Offset? _pointerPos;

  void _updatePos(Offset local, bool active) {
    if (!mounted) return;
    setState(() => _pointerPos = active ? local : null);
  }

  @override
  Widget build(BuildContext context) {
    final c = LivingPaletteScope.of(context);
    final borderColor = widget.highlightBorder
        ? c.c1.withValues(alpha: 0.72)
        : c.c1.withValues(alpha: _pointerPos != null ? 0.52 : 0.20);

    Widget content = LayoutBuilder(
      builder: (context, constraints) {
        Alignment spotlightCenter = Alignment.topLeft;
        if (_pointerPos != null && constraints.maxWidth > 0 && constraints.maxHeight.isFinite && constraints.maxHeight > 0) {
          final dx = ((_pointerPos!.dx / constraints.maxWidth) * 2 - 1).clamp(-1.0, 1.0);
          final dy = ((_pointerPos!.dy / constraints.maxHeight) * 2 - 1).clamp(-1.0, 1.0);
          spotlightCenter = Alignment(dx, dy);
        }

        return ClipRRect(
          borderRadius: BorderRadius.circular(24),
          child: BackdropFilter(
            filter: ImageFilter.blur(sigmaX: 14, sigmaY: 14),
            child: AnimatedContainer(
              duration: const Duration(milliseconds: 140),
              curve: Curves.easeOut,
              padding: widget.padding,
              decoration: BoxDecoration(
                borderRadius: BorderRadius.circular(24),
                color: c.glassTint.withValues(alpha: 0.72),
                border: Border.all(color: borderColor, width: widget.highlightBorder ? 1.4 : 1),
                gradient: _pointerPos == null
                    ? null
                    : RadialGradient(
                        center: spotlightCenter,
                        radius: 1.05,
                        colors: [
                          c.c1.withValues(alpha: 0.18),
                          c.cw.withValues(alpha: 0.06),
                          c.glassTint.withValues(alpha: 0.72),
                        ],
                      ),
              ),
              child: widget.child,
            ),
          ),
        );
      },
    );

    if (widget.onTap != null) {
      content = InkWell(
        borderRadius: BorderRadius.circular(24),
        onTap: widget.onTap,
        child: content,
      );
    }

    return Listener(
      behavior: HitTestBehavior.translucent,
      onPointerDown: (e) => _updatePos(e.localPosition, true),
      onPointerMove: (e) => _updatePos(e.localPosition, true),
      onPointerUp: (_) => _updatePos(Offset.zero, false),
      onPointerCancel: (_) => _updatePos(Offset.zero, false),
      child: MouseRegion(
        onHover: (e) => _updatePos(e.localPosition, true),
        onExit: (_) => _updatePos(Offset.zero, false),
        child: content,
      ),
    );
  }
}

class GlowButton extends StatelessWidget {
  final String label;
  final VoidCallback? onPressed;
  final bool loading;

  const GlowButton({
    super.key,
    required this.label,
    this.onPressed,
    this.loading = false,
  });

  @override
  Widget build(BuildContext context) {
    final c = LivingPaletteScope.of(context);
    final enabled = onPressed != null && !loading;
    return Opacity(
      opacity: enabled ? 1 : 0.55,
      child: DecoratedBox(
        decoration: BoxDecoration(
          borderRadius: BorderRadius.circular(16),
          gradient: LinearGradient(colors: [c.c1, c.c2, c.cw]),
          boxShadow: [
            BoxShadow(
              color: c.c1.withValues(alpha: 0.32),
              blurRadius: 18,
              offset: const Offset(0, 8),
            ),
          ],
        ),
        child: Material(
          color: Colors.transparent,
          child: InkWell(
            borderRadius: BorderRadius.circular(16),
            onTap: enabled ? onPressed : null,
            child: Padding(
              padding: const EdgeInsets.symmetric(horizontal: 18, vertical: 13),
              child: Center(
                child: loading
                    ? const SizedBox(
                        width: 18,
                        height: 18,
                        child: CircularProgressIndicator(strokeWidth: 2, color: Color(0xFF051113)),
                      )
                    : Text(
                        label,
                        textAlign: TextAlign.center,
                        style: const TextStyle(
                          color: Color(0xFF051113),
                          fontWeight: FontWeight.w800,
                          fontSize: 14,
                        ),
                      ),
              ),
            ),
          ),
        ),
      ),
    );
  }
}

class EcgWavePainter extends CustomPainter {
  final Color c1;
  final Color c2;
  final Color cw;
  final double progress;
  final String loadLevel;

  const EcgWavePainter({
    required this.c1,
    required this.c2,
    required this.cw,
    required this.progress,
    this.loadLevel = 'calm',
  });

  @override
  void paint(Canvas canvas, Size size) {
    final h = size.height;
    final w = size.width;
    final mid = h * 0.55;
    final amp = loadLevel == 'high' ? 1.0 : (loadLevel == 'moderate' ? 0.82 : 0.62);

    double py(double delta) => mid + delta * (h * 0.43) * amp;

    final path = Path()
      ..moveTo(0, mid)
      ..lineTo(w * 0.20, mid)
      ..quadraticBezierTo(w * 0.23, mid, w * 0.25, py(-0.55))
      ..quadraticBezierTo(w * 0.265, py(-0.92), w * 0.28, mid)
      ..quadraticBezierTo(w * 0.295, py(0.85), w * 0.31, mid)
      ..quadraticBezierTo(w * 0.33, py(-1.05), w * 0.35, mid)
      ..quadraticBezierTo(w * 0.37, py(0.45), w * 0.39, mid)
      ..lineTo(w * 0.56, mid)
      ..quadraticBezierTo(w * 0.59, mid, w * 0.61, py(-0.52))
      ..quadraticBezierTo(w * 0.625, py(-0.88), w * 0.64, mid)
      ..quadraticBezierTo(w * 0.655, py(0.78), w * 0.67, mid)
      ..quadraticBezierTo(w * 0.69, py(-0.95), w * 0.71, mid)
      ..quadraticBezierTo(w * 0.73, py(0.40), w * 0.75, mid)
      ..lineTo(w, mid);

    final basePaint = Paint()
      ..style = PaintingStyle.stroke
      ..strokeWidth = 1.6
      ..strokeCap = StrokeCap.round
      ..strokeJoin = StrokeJoin.round
      ..color = c1.withValues(alpha: 0.16);
    canvas.drawPath(path, basePaint);

    final metrics = path.computeMetrics().toList();
    if (metrics.isEmpty) return;
    final metric = metrics.first;
    final totalLen = metric.length;
    if (totalLen <= 0) return;

    final t = (progress % 1.0).clamp(0.0, 1.0);
    final endFrac = Curves.easeInOutSine.transform((t / 0.68).clamp(0.0, 1.0));
    final startFrac = Curves.easeInOutSine.transform(((t - 0.30) / 0.70).clamp(0.0, 1.0));
    final opacity = (0.30 + 0.70 * math.sin(math.pi * t)).clamp(0.0, 1.0);

    if (endFrac > startFrac) {
      final segment = metric.extractPath(totalLen * startFrac, totalLen * endFrac);
      final activePaint = Paint()
        ..style = PaintingStyle.stroke
        ..strokeWidth = 2.4
        ..strokeCap = StrokeCap.round
        ..strokeJoin = StrokeJoin.round
        ..shader = LinearGradient(
          colors: [
            c1.withValues(alpha: opacity),
            c2.withValues(alpha: opacity),
            cw.withValues(alpha: opacity),
          ],
        ).createShader(Rect.fromLTWH(0, 0, w, h));

      canvas.drawPath(segment, activePaint);
    }

    // Subtle soft glow on the smoothly advancing leading tip
    final tipFade = math.sin(math.pi * (t / 0.72).clamp(0.0, 1.0));
    if (tipFade > 0.02) {
      final tangent = metric.getTangentForOffset((totalLen * endFrac).clamp(0.0, totalLen));
      if (tangent != null) {
        canvas.drawCircle(
          tangent.position,
          4.5,
          Paint()..color = c1.withValues(alpha: 0.24 * tipFade),
        );
        canvas.drawCircle(
          tangent.position,
          2.0,
          Paint()..color = cw.withValues(alpha: 0.85 * tipFade),
        );
      }
    }
  }

  @override
  bool shouldRepaint(covariant EcgWavePainter oldDelegate) =>
      oldDelegate.c1 != c1 ||
      oldDelegate.c2 != c2 ||
      oldDelegate.cw != cw ||
      oldDelegate.progress != progress ||
      oldDelegate.loadLevel != loadLevel;
}

class TouchGlassOverlay extends StatefulWidget {
  final Widget child;
  const TouchGlassOverlay({super.key, required this.child});

  @override
  State<TouchGlassOverlay> createState() => _TouchGlassOverlayState();
}

class _TouchGlassOverlayState extends State<TouchGlassOverlay> with TickerProviderStateMixin {
  late final AnimationController _fadeCtrl;
  late final AnimationController _rippleCtrl;
  final ValueNotifier<Offset?> _pos = ValueNotifier<Offset?>(null);
  final ValueNotifier<Offset?> _rippleOrigin = ValueNotifier<Offset?>(null);

  @override
  void initState() {
    super.initState();
    _fadeCtrl = AnimationController(vsync: this, duration: const Duration(milliseconds: 260));
    _rippleCtrl = AnimationController(vsync: this, duration: const Duration(milliseconds: 440));
  }

  @override
  void dispose() {
    _fadeCtrl.dispose();
    _rippleCtrl.dispose();
    _pos.dispose();
    _rippleOrigin.dispose();
    super.dispose();
  }

  void _onDown(PointerDownEvent e) {
    _pos.value = e.localPosition;
    _rippleOrigin.value = e.localPosition;
    _fadeCtrl.value = 1.0;
    _rippleCtrl.forward(from: 0.0);
  }

  void _onMove(PointerMoveEvent e) {
    _pos.value = e.localPosition;
    if (_fadeCtrl.value < 1.0) {
      _fadeCtrl.value = 1.0;
    }
  }

  void _onHover(PointerEvent e) {
    _pos.value = e.localPosition;
    if (_fadeCtrl.value < 1.0) {
      _fadeCtrl.value = 1.0;
    }
  }

  void _onEnd() {
    _fadeCtrl.reverse();
  }

  @override
  Widget build(BuildContext context) {
    final c = LivingPaletteScope.of(context);
    return Listener(
      behavior: HitTestBehavior.translucent,
      onPointerDown: _onDown,
      onPointerMove: _onMove,
      onPointerHover: _onHover,
      onPointerUp: (_) => _onEnd(),
      onPointerCancel: (_) => _onEnd(),
      child: Stack(
        fit: StackFit.expand,
        children: [
          widget.child,
          Positioned.fill(
            child: IgnorePointer(
              child: AnimatedBuilder(
                animation: Listenable.merge([_fadeCtrl, _rippleCtrl, _pos, _rippleOrigin]),
                builder: (context, _) {
                  final pos = _pos.value;
                  final rippleOrigin = _rippleOrigin.value;
                  if (pos == null && rippleOrigin == null) {
                    return const SizedBox.shrink();
                  }
                  if (_fadeCtrl.value <= 0.001 && (!_rippleCtrl.isAnimating || _rippleCtrl.value >= 1.0)) {
                    return const SizedBox.shrink();
                  }
                  return CustomPaint(
                    painter: _TouchGlassPainter(
                      pos: pos,
                      fade: Curves.easeOut.transform(_fadeCtrl.value),
                      rippleOrigin: rippleOrigin,
                      rippleProgress: _rippleCtrl.isAnimating ? _rippleCtrl.value : 1.0,
                      c1: c.c1,
                      c2: c.c2,
                      cw: c.cw,
                    ),
                  );
                },
              ),
            ),
          ),
        ],
      ),
    );
  }
}

class _TouchGlassPainter extends CustomPainter {
  final Offset? pos;
  final double fade;
  final Offset? rippleOrigin;
  final double rippleProgress;
  final Color c1;
  final Color c2;
  final Color cw;

  const _TouchGlassPainter({
    required this.pos,
    required this.fade,
    required this.rippleOrigin,
    required this.rippleProgress,
    required this.c1,
    required this.c2,
    required this.cw,
  });

  @override
  void paint(Canvas canvas, Size size) {
    if (pos != null && fade > 0.001) {
      // Soft ambient spotlight aura following the finger
      const auraRadius = 92.0;
      final auraRect = Rect.fromCircle(center: pos!, radius: auraRadius);
      final auraPaint = Paint()
        ..shader = RadialGradient(
          colors: [
            c1.withValues(alpha: 0.24 * fade),
            c2.withValues(alpha: 0.10 * fade),
            Colors.transparent,
          ],
          stops: const [0.0, 0.45, 1.0],
        ).createShader(auraRect);
      canvas.drawCircle(pos!, auraRadius, auraPaint);

      // Luminous liquid-glass orb under the touch point
      const glassRadius = 24.0;
      final glassRect = Rect.fromCircle(center: pos!, radius: glassRadius);
      final glassFill = Paint()
        ..shader = RadialGradient(
          center: const Alignment(-0.35, -0.35),
          colors: [
            Colors.white.withValues(alpha: 0.34 * fade),
            c1.withValues(alpha: 0.22 * fade),
            c2.withValues(alpha: 0.06 * fade),
          ],
        ).createShader(glassRect);
      canvas.drawCircle(pos!, glassRadius, glassFill);

      final glassRim = Paint()
        ..style = PaintingStyle.stroke
        ..strokeWidth = 1.4
        ..shader = LinearGradient(
          begin: Alignment.topLeft,
          end: Alignment.bottomRight,
          colors: [
            Colors.white.withValues(alpha: 0.72 * fade),
            c1.withValues(alpha: 0.55 * fade),
            cw.withValues(alpha: 0.42 * fade),
          ],
        ).createShader(glassRect);
      canvas.drawCircle(pos!, glassRadius, glassRim);
    }

    // Expanding glass tap ripple
    if (rippleOrigin != null && rippleProgress < 1.0) {
      final eased = Curves.easeOutCubic.transform(rippleProgress);
      final alpha = (1.0 - rippleProgress) * 0.55;
      final r = 18.0 + eased * 44.0;
      final ripplePaint = Paint()
        ..style = PaintingStyle.stroke
        ..strokeWidth = 1.8 * (1.0 - rippleProgress * 0.5)
        ..color = Color.lerp(c1, cw, eased)!.withValues(alpha: alpha);
      canvas.drawCircle(rippleOrigin!, r, ripplePaint);
    }
  }

  @override
  bool shouldRepaint(covariant _TouchGlassPainter oldDelegate) =>
      oldDelegate.pos != pos ||
      oldDelegate.fade != fade ||
      oldDelegate.rippleOrigin != rippleOrigin ||
      oldDelegate.rippleProgress != rippleProgress ||
      oldDelegate.c1 != c1 ||
      oldDelegate.c2 != c2 ||
      oldDelegate.cw != cw;
}
