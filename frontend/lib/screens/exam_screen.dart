import 'dart:async';
import 'dart:convert';
import 'package:material_ui/material_ui.dart';
import 'package:shared_preferences/shared_preferences.dart';
import '../models/models.dart';
import '../services/api.dart';
import '../theme.dart';
import '../widgets/question_widgets.dart';
import 'result_screen.dart';

/// Màn hình làm bài: đếm ngược, lưu tạm đáp án, đổi/hủy lựa chọn, cảnh báo sắp hết giờ, tự thu bài.
class ExamScreen extends StatefulWidget {
  final AttemptPaper paper;
  const ExamScreen({super.key, required this.paper});
  @override
  State<ExamScreen> createState() => _ExamScreenState();
}

class _ExamScreenState extends State<ExamScreen> with SingleTickerProviderStateMixin {
  late final AttemptPaper paper = widget.paper;
  late final TabController _tabs = TabController(length: paper.parts.length, vsync: this);
  final Map<int, GlobalKey> _keys = {};
  final Map<int, int?> _dirty = {};

  late DateTime _deadline;
  Timer? _ticker;
  Timer? _syncTimer;
  int _remaining = 0;
  bool _locked = false;
  bool _submitting = false;
  bool _warned5 = false;
  bool _warned1 = false;

  String get _prefsKey => 'ans_${paper.attemptId}';

  @override
  void initState() {
    super.initState();
    // Dựa trên số giây còn lại do SERVER trả về (không phụ thuộc đồng hồ điện thoại)
    _deadline = DateTime.now().add(Duration(seconds: paper.remainingSeconds));
    _remaining = paper.remainingSeconds;
    _restoreLocal();
    _ticker = Timer.periodic(const Duration(seconds: 1), (_) => _tick());
    if (_remaining <= 0) WidgetsBinding.instance.addPostFrameCallback((_) => _timeUp());
  }

  @override
  void dispose() {
    _ticker?.cancel();
    _syncTimer?.cancel();
    _tabs.dispose();
    super.dispose();
  }

  // ------------------------------------------------ lưu tạm đáp án
  Future<void> _restoreLocal() async {
    final p = await SharedPreferences.getInstance();
    final raw = p.getString(_prefsKey);
    if (raw == null || !mounted) return;
    final map = jsonDecode(raw) as Map<String, dynamic>;
    setState(() {
      for (final q in paper.allQuestions) {
        if (map.containsKey('${q.questionId}')) {
          q.selectedOptionId = map['${q.questionId}'] as int?;
        }
      }
    });
  }

  Future<void> _persistLocal() async {
    final p = await SharedPreferences.getInstance();
    await p.setString(
      _prefsKey,
      jsonEncode({for (final q in paper.allQuestions) '${q.questionId}': q.selectedOptionId}),
    );
  }

  Map<int, int?> get _answers => {for (final q in paper.allQuestions) q.questionId: q.selectedOptionId};
  int get _answered => paper.allQuestions.where((q) => q.selectedOptionId != null).length;

  void _select(PaperQuestion q, PaperOption o) {
    if (_locked) return;
    setState(() {
      // chạm lần nữa vào đáp án đang chọn = hủy lựa chọn
      q.selectedOptionId = q.selectedOptionId == o.id ? null : o.id;
    });
    _dirty[q.questionId] = q.selectedOptionId;
    _persistLocal();
    _syncTimer?.cancel();
    _syncTimer = Timer(const Duration(seconds: 3), _sync);
  }

  Future<void> _sync() async {
    if (_dirty.isEmpty || _locked) return;
    final batch = Map<int, int?>.from(_dirty);
    try {
      await Api.instance.saveAnswers(paper.attemptId, batch);
      batch.forEach((k, v) {
        if (_dirty[k] == v) _dirty.remove(k);
      });
    } catch (_) {
      // sẽ gửi lại cùng lúc nộp bài
    }
  }

  // ------------------------------------------------ đồng hồ
  void _tick() {
    if (!mounted || _locked) return;
    final r = _deadline.difference(DateTime.now()).inSeconds;
    setState(() => _remaining = r);
    if (r <= 300 && r > 0 && !_warned5) {
      _warned5 = true;
      _snack('Còn 5 phút! Hãy kiểm tra lại các câu chưa trả lời.');
    }
    if (r <= 60 && r > 0 && !_warned1) {
      _warned1 = true;
      _snack('Chỉ còn 1 phút! Bài thi sẽ tự động được thu.');
    }
    if (r <= 0) _timeUp();
  }

  void _snack(String m) {
    ScaffoldMessenger.of(context)
      ..hideCurrentSnackBar()
      ..showSnackBar(SnackBar(
        content: Text(m),
        duration: const Duration(seconds: 5),
        behavior: SnackBarBehavior.floating,
      ));
  }

  Future<void> _timeUp() async {
    if (_locked) return;
    setState(() {
      _locked = true; // khóa quyền chọn đáp án
      _remaining = 0;
    });
    _ticker?.cancel();
    if (!mounted) return;
    showDialog(
      context: context,
      barrierDismissible: false,
      builder: (_) => const AlertDialog(
        title: Text('Hết giờ làm bài'),
        content: Row(children: [
          CircularProgressIndicator(),
          SizedBox(width: 18),
          Expanded(child: Text('Hệ thống đang tự động thu bài của bạn...')),
        ]),
      ),
    );
    await _submit(auto: true);
  }

  // ------------------------------------------------ nộp bài
  Future<void> _confirmSubmit() async {
    if (_locked || _submitting) return;
    final blank = paper.totalQuestions - _answered;
    final ok = await showDialog<bool>(
      context: context,
      builder: (ctx) => AlertDialog(
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(20)),
        title: const Text('Nộp bài?'),
        content: Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.start, children: [
          Text('Bạn đã trả lời $_answered/${paper.totalQuestions} câu.'),
          const SizedBox(height: 8),
          if (blank > 0)
            Container(
              padding: const EdgeInsets.all(10),
              decoration: BoxDecoration(color: const Color(0xFFFEF3C7), borderRadius: BorderRadius.circular(10)),
              child: Row(children: [
                const Icon(Icons.warning_amber_rounded, color: Color(0xFF92400E)),
                const SizedBox(width: 8),
                Expanded(
                  child: Text('Còn $blank câu chưa hoàn thành!',
                      style: const TextStyle(color: Color(0xFF92400E), fontWeight: FontWeight.w700)),
                ),
              ]),
            ),
          const SizedBox(height: 8),
          const Text('Sau khi nộp bạn không thể sửa bài làm.'),
        ]),
        actions: [
          TextButton(onPressed: () => Navigator.pop(ctx, false), child: const Text('Làm tiếp')),
          FilledButton(
            style: FilledButton.styleFrom(minimumSize: const Size(110, 44)),
            onPressed: () => Navigator.pop(ctx, true),
            child: const Text('Nộp bài'),
          ),
        ],
      ),
    );
    if (ok == true) await _submit(auto: false);
  }

  Future<void> _submit({required bool auto}) async {
    if (_submitting) return;
    _submitting = true;
    if (!auto) {
      showDialog(
        context: context,
        barrierDismissible: false,
        builder: (_) => const Center(child: CircularProgressIndicator()),
      );
    }
    try {
      final result = await Api.instance.submit(paper.attemptId, _answers, auto: auto);
      final p = await SharedPreferences.getInstance();
      await p.remove(_prefsKey);
      if (!mounted) return;
      Navigator.of(context).pop(); // đóng dialog đang mở (loading / hết giờ)
      Navigator.of(context).pushReplacement(MaterialPageRoute(builder: (_) => ResultScreen(result: result)));
    } catch (e) {
      _submitting = false;
      if (!mounted) return;
      Navigator.of(context).pop();
      if (auto) {
        // thu bài tự động thất bại (mất mạng): cho phép thử lại, KHÔNG cho sửa đáp án
        showDialog(
          context: context,
          barrierDismissible: false,
          builder: (ctx) => AlertDialog(
            title: const Text('Chưa thu được bài'),
            content: Text('$e\n\nĐáp án của bạn đã được lưu trên máy. Hãy kiểm tra kết nối rồi thử lại.'),
            actions: [
              FilledButton(
                style: FilledButton.styleFrom(minimumSize: const Size(110, 44)),
                onPressed: () {
                  Navigator.pop(ctx);
                  showDialog(
                    context: context,
                    barrierDismissible: false,
                    builder: (_) => const Center(child: CircularProgressIndicator()),
                  );
                  _submit(auto: true);
                },
                child: const Text('Thử lại'),
              ),
            ],
          ),
        );
      } else {
        _snack(e.toString());
      }
    }
  }

  // ------------------------------------------------ điều hướng câu hỏi
  void _showNavigator() {
    showModalBottomSheet(
      context: context,
      isScrollControlled: true,
      shape: const RoundedRectangleBorder(borderRadius: BorderRadius.vertical(top: Radius.circular(24))),
      builder: (ctx) => DraggableScrollableSheet(
        expand: false,
        initialChildSize: 0.7,
        maxChildSize: 0.92,
        builder: (_, sc) => ListView(controller: sc, padding: const EdgeInsets.all(20), children: [
          Row(children: [
            const Expanded(
              child: Text('Danh sách câu hỏi', style: TextStyle(fontSize: 18, fontWeight: FontWeight.w800)),
            ),
            _legend(AppColors.primary, 'Đã làm'),
            const SizedBox(width: 10),
            _legend(const Color(0xFFCBD5E1), 'Chưa làm'),
          ]),
          const SizedBox(height: 14),
          for (var pi = 0; pi < paper.parts.length; pi++) ...[
            Text('Part ${paper.parts[pi].partNumber}',
                style: const TextStyle(fontWeight: FontWeight.w800, color: AppColors.primaryDark)),
            const SizedBox(height: 8),
            Wrap(spacing: 8, runSpacing: 8, children: [
              for (final q in paper.parts[pi].sections.expand((s) => s.questions))
                InkWell(
                  borderRadius: BorderRadius.circular(10),
                  onTap: () {
                    Navigator.pop(ctx);
                    _jumpTo(pi, q);
                  },
                  child: Container(
                    width: 46,
                    height: 40,
                    alignment: Alignment.center,
                    decoration: BoxDecoration(
                      color: q.selectedOptionId != null ? AppColors.primary : Colors.white,
                      border: Border.all(
                          color: q.selectedOptionId != null ? AppColors.primary : const Color(0xFFCBD5E1)),
                      borderRadius: BorderRadius.circular(10),
                    ),
                    child: Text('${q.number}',
                        style: TextStyle(
                            fontWeight: FontWeight.w700,
                            color: q.selectedOptionId != null ? Colors.white : AppColors.muted)),
                  ),
                ),
            ]),
            const SizedBox(height: 16),
          ],
        ]),
      ),
    );
  }

  Widget _legend(Color c, String t) => Row(children: [
        Container(width: 12, height: 12, decoration: BoxDecoration(color: c, borderRadius: BorderRadius.circular(3))),
        const SizedBox(width: 4),
        Text(t, style: const TextStyle(fontSize: 12, color: AppColors.muted)),
      ]);

  void _jumpTo(int partIndex, PaperQuestion q) {
    _tabs.animateTo(partIndex);
    Future.delayed(const Duration(milliseconds: 350), () {
      final ctx = _keys[q.questionId]?.currentContext;
      if (ctx != null) {
        Scrollable.ensureVisible(ctx, duration: const Duration(milliseconds: 350), alignment: 0.05);
      }
    });
  }

  Future<bool> _confirmExit() async {
    final ok = await showDialog<bool>(
      context: context,
      builder: (ctx) => AlertDialog(
        title: const Text('Thoát khỏi bài thi?'),
        content: const Text(
            'Đáp án đã chọn được lưu tạm và đồng hồ vẫn tiếp tục chạy. Bạn có thể vào lại để làm tiếp nếu còn thời gian.'),
        actions: [
          TextButton(onPressed: () => Navigator.pop(ctx, false), child: const Text('Ở lại')),
          TextButton(onPressed: () => Navigator.pop(ctx, true), child: const Text('Thoát')),
        ],
      ),
    );
    if (ok == true) {
      await _sync();
      await _persistLocal();
    }
    return ok == true;
  }

  // ------------------------------------------------ giao diện
  @override
  Widget build(BuildContext context) {
    final low = _remaining <= 300;
    final danger = _remaining <= 60;
    final timerColor = danger ? AppColors.bad : (low ? const Color(0xFFD97706) : AppColors.primary);

    return PopScope(
      canPop: false,
      onPopInvokedWithResult: (didPop, _) async {
        if (didPop || _locked) return;
        if (await _confirmExit() && mounted) Navigator.of(context).pop();
      },
      child: Scaffold(
        appBar: AppBar(
          titleSpacing: 0,
          leading: IconButton(
            icon: const Icon(Icons.close),
            onPressed: _locked
                ? null
                : () async {
                    if (await _confirmExit() && mounted) Navigator.of(context).pop();
                  },
          ),
          title: Text(paper.examName,
              maxLines: 1,
              overflow: TextOverflow.ellipsis,
              style: const TextStyle(fontSize: 16, fontWeight: FontWeight.w800)),
          actions: [
            Container(
              margin: const EdgeInsets.only(right: 12),
              padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 6),
              decoration: BoxDecoration(
                color: timerColor.withValues(alpha: 0.12),
                borderRadius: BorderRadius.circular(20),
              ),
              child: Row(children: [
                Icon(Icons.timer_outlined, size: 18, color: timerColor),
                const SizedBox(width: 5),
                Text(
                  fmtTime(_remaining),
                  style: TextStyle(
                    fontWeight: FontWeight.w900,
                    fontSize: 16,
                    color: timerColor,
                    fontFeatures: const [FontFeature.tabularFigures()],
                  ),
                ),
              ]),
            ),
          ],
          bottom: TabBar(
            controller: _tabs,
            labelStyle: const TextStyle(fontWeight: FontWeight.w800),
            tabs: [for (final p in paper.parts) Tab(text: 'Part ${p.partNumber}')],
          ),
        ),
        body: Column(children: [
          if (low)
            Container(
              width: double.infinity,
              padding: const EdgeInsets.symmetric(vertical: 6, horizontal: 14),
              color: danger ? const Color(0xFFFEE2E2) : const Color(0xFFFEF3C7),
              child: Text(
                _locked
                    ? 'Đã hết giờ - bài thi bị khóa'
                    : (danger ? 'Sắp hết giờ! Còn dưới 1 phút.' : 'Sắp hết giờ: còn dưới 5 phút.'),
                style: TextStyle(
                  fontWeight: FontWeight.w700,
                  color: danger ? AppColors.bad : const Color(0xFF92400E),
                ),
              ),
            ),
          Expanded(
            child: TabBarView(
              controller: _tabs,
              children: [
                for (final part in paper.parts)
                  ListView(
                    padding: const EdgeInsets.fromLTRB(14, 14, 14, 24),
                    children: [
                      Container(
                        padding: const EdgeInsets.all(12),
                        margin: const EdgeInsets.only(bottom: 14),
                        decoration: BoxDecoration(
                          color: const Color(0xFFFFF7ED),
                          borderRadius: BorderRadius.circular(12),
                          border: const Border(left: BorderSide(color: AppColors.accent, width: 4)),
                        ),
                        child: Text(part.directions, style: const TextStyle(fontSize: 13, height: 1.4)),
                      ),
                      for (final s in part.sections)
                        SectionView(section: s, keys: _keys, locked: _locked, onSelect: _select),
                    ],
                  ),
              ],
            ),
          ),
        ]),
        bottomNavigationBar: Container(
          padding: const EdgeInsets.fromLTRB(14, 10, 14, 14),
          decoration: const BoxDecoration(
            color: Colors.white,
            boxShadow: [BoxShadow(color: Color(0x1A000000), blurRadius: 10)],
          ),
          child: SafeArea(
            top: false,
            child: Row(children: [
              OutlinedButton.icon(
                style: OutlinedButton.styleFrom(
                  minimumSize: const Size(0, 50),
                  shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(14)),
                ),
                onPressed: _showNavigator,
                icon: const Icon(Icons.grid_view_rounded),
                label: Text('$_answered/${paper.totalQuestions}'),
              ),
              const SizedBox(width: 12),
              Expanded(
                child: FilledButton.icon(
                  onPressed: _locked ? null : _confirmSubmit,
                  icon: const Icon(Icons.send_rounded),
                  label: const Text('Nộp bài'),
                ),
              ),
            ]),
          ),
        ),
      ),
    );
  }
}
