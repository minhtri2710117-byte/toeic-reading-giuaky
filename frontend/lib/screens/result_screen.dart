import 'package:material_ui/material_ui.dart';
import '../models/models.dart';
import '../services/api.dart';
import '../theme.dart';
import '../widgets/question_widgets.dart';

/// Hiển thị kết quả: tổng số câu đúng / sai / bỏ qua (chấm tự động) + xem lại đáp án.
class ResultScreen extends StatefulWidget {
  final AttemptResult? result;
  final int? attemptId;
  const ResultScreen({super.key, this.result, this.attemptId});
  @override
  State<ResultScreen> createState() => _ResultScreenState();
}

class _ResultScreenState extends State<ResultScreen> {
  late final Future<AttemptResult> _future =
      widget.result != null ? Future.value(widget.result!) : Api.instance.getResult(widget.attemptId!);

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(title: const Text('Kết quả bài thi', style: TextStyle(fontWeight: FontWeight.w800))),
      body: FutureBuilder<AttemptResult>(
        future: _future,
        builder: (context, snap) {
          if (snap.connectionState != ConnectionState.done) {
            return const Center(child: CircularProgressIndicator());
          }
          if (snap.hasError) {
            return Center(child: Padding(padding: const EdgeInsets.all(24), child: Text(snap.error.toString())));
          }
          final r = snap.data!;
          final ratio = r.totalQuestions == 0 ? 0.0 : r.correct / r.totalQuestions;
          return ListView(padding: const EdgeInsets.all(18), children: [
            Container(
              padding: const EdgeInsets.all(22),
              decoration: BoxDecoration(
                gradient: const LinearGradient(colors: [AppColors.primaryDark, AppColors.primary]),
                borderRadius: BorderRadius.circular(24),
                boxShadow: const [BoxShadow(color: Color(0x402563EB), blurRadius: 18, offset: Offset(0, 8))],
              ),
              child: Column(children: [
                Text(r.examName,
                    textAlign: TextAlign.center,
                    style: const TextStyle(color: Colors.white, fontSize: 17, fontWeight: FontWeight.w800)),
                if (r.autoSubmitted)
                  const Padding(
                    padding: EdgeInsets.only(top: 4),
                    child: Text('Bài thi được thu tự động khi hết giờ',
                        style: TextStyle(color: Color(0xFFFDE68A), fontSize: 12.5)),
                  ),
                const SizedBox(height: 18),
                SizedBox(
                  width: 150,
                  height: 150,
                  child: Stack(alignment: Alignment.center, children: [
                    SizedBox(
                      width: 150,
                      height: 150,
                      child: CircularProgressIndicator(
                        value: ratio,
                        strokeWidth: 12,
                        backgroundColor: Colors.white24,
                        color: const Color(0xFF86EFAC),
                        strokeCap: StrokeCap.round,
                      ),
                    ),
                    Column(mainAxisSize: MainAxisSize.min, children: [
                      Text('${r.correct}',
                          style: const TextStyle(color: Colors.white, fontSize: 44, fontWeight: FontWeight.w900)),
                      Text('/ ${r.totalQuestions} câu đúng',
                          style: const TextStyle(color: Color(0xFFDBEAFE), fontSize: 12.5)),
                    ]),
                  ]),
                ),
                const SizedBox(height: 16),
                Container(
                  padding: const EdgeInsets.symmetric(horizontal: 18, vertical: 8),
                  decoration: BoxDecoration(
                    color: Colors.white.withValues(alpha: 0.15),
                    borderRadius: BorderRadius.circular(30),
                  ),
                  child: Text('Điểm ước tính: ${r.score} / 495',
                      style: const TextStyle(color: Colors.white, fontWeight: FontWeight.w800, fontSize: 16)),
                ),
              ]),
            ),
            const SizedBox(height: 16),
            Row(children: [
              _stat('Đúng', r.correct, AppColors.ok, Icons.check_circle_outline),
              const SizedBox(width: 10),
              _stat('Sai', r.wrong, AppColors.bad, Icons.cancel_outlined),
              const SizedBox(width: 10),
              _stat('Bỏ qua', r.skipped, AppColors.muted, Icons.remove_circle_outline),
            ]),
            const SizedBox(height: 12),
            Container(
              padding: const EdgeInsets.all(14),
              decoration: cardDecoration(),
              child: Row(children: [
                const Icon(Icons.timer_outlined, color: AppColors.primary),
                const SizedBox(width: 10),
                Text('Thời gian làm bài: ${fmtTime(r.usedSeconds)}', style: const TextStyle(fontWeight: FontWeight.w600)),
              ]),
            ),
            const SizedBox(height: 18),
            FilledButton.icon(
              onPressed: () =>
                  Navigator.of(context).push(MaterialPageRoute(builder: (_) => ReviewScreen(result: r))),
              icon: const Icon(Icons.fact_check_outlined),
              label: const Text('Xem lại đáp án & gợi ý'),
            ),
            const SizedBox(height: 10),
            OutlinedButton(
              style: OutlinedButton.styleFrom(
                minimumSize: const Size.fromHeight(50),
                shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(14)),
              ),
              onPressed: () => Navigator.of(context).popUntil((route) => route.isFirst),
              child: const Text('Về trang chủ'),
            ),
          ]);
        },
      ),
    );
  }

  Widget _stat(String label, int v, Color c, IconData icon) => Expanded(
        child: Container(
          padding: const EdgeInsets.symmetric(vertical: 16),
          decoration: cardDecoration(),
          child: Column(children: [
            Icon(icon, color: c),
            const SizedBox(height: 4),
            Text('$v', style: TextStyle(fontSize: 26, fontWeight: FontWeight.w900, color: c)),
            Text(label, style: const TextStyle(color: AppColors.muted)),
          ]),
        ),
      );
}

class ReviewScreen extends StatefulWidget {
  final AttemptResult result;
  const ReviewScreen({super.key, required this.result});
  @override
  State<ReviewScreen> createState() => _ReviewScreenState();
}

class _ReviewScreenState extends State<ReviewScreen> with SingleTickerProviderStateMixin {
  late final TabController _tabs = TabController(length: widget.result.paper.parts.length, vsync: this);
  final Map<int, GlobalKey> _keys = {};
  int _filter = 0; // 0 tất cả, 1 sai, 2 bỏ qua

  @override
  void dispose() {
    _tabs.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final paper = widget.result.paper;
    bool show(PaperQuestion q) =>
        _filter == 0 ||
        (_filter == 1 && q.selectedOptionId != null && q.isCorrect != true) ||
        (_filter == 2 && q.selectedOptionId == null);
    return Scaffold(
      appBar: AppBar(
        title: const Text('Xem lại bài làm', style: TextStyle(fontWeight: FontWeight.w800)),
        bottom: TabBar(controller: _tabs, tabs: [for (final p in paper.parts) Tab(text: 'Part ${p.partNumber}')]),
      ),
      body: Column(children: [
        Padding(
          padding: const EdgeInsets.fromLTRB(14, 10, 14, 0),
          child: SegmentedButton<int>(
            segments: const [
              ButtonSegment(value: 0, label: Text('Tất cả')),
              ButtonSegment(value: 1, label: Text('Câu sai')),
              ButtonSegment(value: 2, label: Text('Bỏ qua')),
            ],
            selected: {_filter},
            onSelectionChanged: (s) => setState(() => _filter = s.first),
          ),
        ),
        Expanded(
          child: TabBarView(controller: _tabs, children: [
            for (final part in paper.parts)
              ListView(padding: const EdgeInsets.all(14), children: [
                for (final s in part.sections)
                  if (s.questions.any(show))
                    SectionView(section: s.filtered(show), keys: _keys, review: true),
              ]),
          ]),
        ),
      ]),
    );
  }
}
