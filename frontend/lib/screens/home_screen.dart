import 'package:material_ui/material_ui.dart';
import '../models/models.dart';
import '../services/api.dart';
import '../theme.dart';
import 'exam_screen.dart';
import 'login_screen.dart';
import 'result_screen.dart';

class HomeScreen extends StatefulWidget {
  const HomeScreen({super.key});
  @override
  State<HomeScreen> createState() => _HomeScreenState();
}

class _HomeScreenState extends State<HomeScreen> {
  int _tab = 0;

  @override
  Widget build(BuildContext context) {
    final pages = [const _ExamListTab(), const _HistoryTab(), const _AccountTab()];
    return Scaffold(
      body: SafeArea(child: pages[_tab]),
      bottomNavigationBar: NavigationBar(
        selectedIndex: _tab,
        onDestinationSelected: (i) => setState(() => _tab = i),
        backgroundColor: Colors.white,
        destinations: const [
          NavigationDestination(icon: Icon(Icons.assignment_outlined), selectedIcon: Icon(Icons.assignment), label: 'Đề thi'),
          NavigationDestination(icon: Icon(Icons.history), selectedIcon: Icon(Icons.history), label: 'Lịch sử'),
          NavigationDestination(icon: Icon(Icons.person_outline), selectedIcon: Icon(Icons.person), label: 'Tài khoản'),
        ],
      ),
    );
  }
}

void _handleError(BuildContext context, Object e) {
  if (e is ApiException && e.unauthorized) {
    Api.instance.logout();
    Navigator.of(context).pushAndRemoveUntil(MaterialPageRoute(builder: (_) => const LoginScreen()), (_) => false);
    return;
  }
  ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text(e.toString())));
}

// ============================================================ danh sách đề thi
class _ExamListTab extends StatefulWidget {
  const _ExamListTab();
  @override
  State<_ExamListTab> createState() => _ExamListTabState();
}

class _ExamListTabState extends State<_ExamListTab> {
  late Future<List<ExamItem>> _future;

  @override
  void initState() {
    super.initState();
    _future = Api.instance.getExams();
  }

  Future<void> _reload() async {
    setState(() => _future = Api.instance.getExams());
    await _future.catchError((_) => <ExamItem>[]);
  }

  Future<void> _start(ExamItem e) async {
    final resume = e.inProgressAttemptId != null;
    final ok = await showModalBottomSheet<bool>(
      context: context,
      shape: const RoundedRectangleBorder(borderRadius: BorderRadius.vertical(top: Radius.circular(24))),
      builder: (ctx) => Padding(
        padding: const EdgeInsets.fromLTRB(22, 20, 22, 26),
        child: Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.start, children: [
          Text(e.name, style: const TextStyle(fontSize: 20, fontWeight: FontWeight.w800)),
          const SizedBox(height: 12),
          _rule(Icons.timer_outlined, 'Thời gian làm bài ${e.durationMinutes} phút, đếm ngược theo thời gian thực.'),
          _rule(Icons.quiz_outlined, '${e.totalQuestions} câu hỏi (Part 5, 6, 7).'),
          _rule(Icons.touch_app_outlined, 'Có thể đổi hoặc hủy lựa chọn trước khi nộp bài.'),
          _rule(Icons.alarm_on_outlined, 'Hết giờ hệ thống tự động thu bài và khóa quyền chọn đáp án.'),
          const SizedBox(height: 16),
          FilledButton(onPressed: () => Navigator.pop(ctx, true), child: Text(resume ? 'Tiếp tục làm bài' : 'Bắt đầu làm bài')),
        ]),
      ),
    );
    if (ok != true || !mounted) return;
    showDialog(context: context, barrierDismissible: false, builder: (_) => const Center(child: CircularProgressIndicator()));
    try {
      final paper = await Api.instance.startAttempt(e.id);
      if (!mounted) return;
      Navigator.of(context).pop(); // đóng loading
      await Navigator.of(context).push(MaterialPageRoute(builder: (_) => ExamScreen(paper: paper)));
      _reload();
    } catch (err) {
      if (!mounted) return;
      Navigator.of(context).pop();
      _handleError(context, err);
    }
  }

  Widget _rule(IconData i, String t) => Padding(
        padding: const EdgeInsets.symmetric(vertical: 5),
        child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Icon(i, size: 20, color: AppColors.primary),
          const SizedBox(width: 10),
          Expanded(child: Text(t)),
        ]),
      );

  @override
  Widget build(BuildContext context) {
    return RefreshIndicator(
      onRefresh: _reload,
      child: ListView(physics: const AlwaysScrollableScrollPhysics(), padding: const EdgeInsets.fromLTRB(18, 14, 18, 18), children: [
        Container(
          padding: const EdgeInsets.all(20),
          decoration: BoxDecoration(
            gradient: const LinearGradient(colors: [AppColors.primaryDark, AppColors.primary, Color(0xFF60A5FA)]),
            borderRadius: BorderRadius.circular(22),
            boxShadow: const [BoxShadow(color: Color(0x402563EB), blurRadius: 18, offset: Offset(0, 8))],
          ),
          child: Row(children: [
            Expanded(
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Text('Xin chào, ${Api.instance.fullName.isEmpty ? Api.instance.userName : Api.instance.fullName}',
                    style: const TextStyle(color: Colors.white, fontSize: 20, fontWeight: FontWeight.w800)),
                const SizedBox(height: 6),
                const Text('Chọn một đề thi bên dưới để bắt đầu làm bài TOEIC Reading.', style: TextStyle(color: Color(0xFFDBEAFE))),
              ]),
            ),
            const Icon(Icons.school_rounded, color: Colors.white54, size: 54),
          ]),
        ),
        const SizedBox(height: 18),
        const Text('Đề thi đang mở', style: TextStyle(fontSize: 18, fontWeight: FontWeight.w800)),
        const SizedBox(height: 10),
        FutureBuilder<List<ExamItem>>(
          future: _future,
          builder: (context, snap) {
            if (snap.connectionState != ConnectionState.done) {
              return const Padding(padding: EdgeInsets.all(40), child: Center(child: CircularProgressIndicator()));
            }
            if (snap.hasError) {
              WidgetsBinding.instance.addPostFrameCallback((_) {
                if (snap.error is ApiException && (snap.error as ApiException).unauthorized && mounted) _handleError(context, snap.error!);
              });
              return _Message(icon: Icons.wifi_off_rounded, text: snap.error.toString(), action: 'Thử lại', onTap: _reload);
            }
            final list = snap.data!;
            if (list.isEmpty) {
              return const _Message(icon: Icons.inbox_outlined, text: 'Hiện chưa có đề thi nào được giảng viên mở. Kéo xuống để làm mới.');
            }
            return Column(children: list.map(_examCard).toList());
          },
        ),
      ]),
    );
  }

  Widget _examCard(ExamItem e) {
    final resume = e.inProgressAttemptId != null;
    return Container(
      margin: const EdgeInsets.only(bottom: 14),
      padding: const EdgeInsets.all(18),
      decoration: cardDecoration(),
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Row(children: [
          Container(
            padding: const EdgeInsets.all(10),
            decoration: BoxDecoration(color: const Color(0xFFEFF6FF), borderRadius: BorderRadius.circular(14)),
            child: const Icon(Icons.description_rounded, color: AppColors.primary),
          ),
          const SizedBox(width: 12),
          Expanded(child: Text(e.name, style: const TextStyle(fontSize: 17, fontWeight: FontWeight.w800))),
        ]),
        const SizedBox(height: 14),
        Wrap(spacing: 8, runSpacing: 8, children: [
          _chip(Icons.timer_outlined, '${e.durationMinutes} phút'),
          _chip(Icons.quiz_outlined, '${e.totalQuestions} câu'),
          if (e.attemptCount > 0) _chip(Icons.repeat, '${e.attemptCount} lần thi'),
          if (e.bestScore != null) _chip(Icons.emoji_events_outlined, 'Cao nhất ${e.bestScore}', color: AppColors.accent),
        ]),
        const SizedBox(height: 14),
        FilledButton.icon(
          onPressed: () => _start(e),
          icon: Icon(resume ? Icons.play_circle_outline : Icons.play_arrow_rounded),
          label: Text(resume ? 'Tiếp tục làm bài' : 'Bắt đầu thi'),
        ),
      ]),
    );
  }

  Widget _chip(IconData i, String t, {Color color = AppColors.primary}) => Container(
        padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 6),
        decoration: BoxDecoration(color: color.withValues(alpha: 0.1), borderRadius: BorderRadius.circular(20)),
        child: Row(mainAxisSize: MainAxisSize.min, children: [
          Icon(i, size: 16, color: color),
          const SizedBox(width: 5),
          Text(t, style: TextStyle(fontSize: 13, color: color, fontWeight: FontWeight.w600)),
        ]),
      );
}

class _Message extends StatelessWidget {
  final IconData icon;
  final String text;
  final String? action;
  final VoidCallback? onTap;
  const _Message({required this.icon, required this.text, this.action, this.onTap});
  @override
  Widget build(BuildContext context) => Container(
        width: double.infinity,
        padding: const EdgeInsets.all(28),
        decoration: cardDecoration(),
        child: Column(children: [
          Icon(icon, size: 46, color: AppColors.muted),
          const SizedBox(height: 10),
          Text(text, textAlign: TextAlign.center, style: const TextStyle(color: AppColors.muted)),
          if (action != null) ...[const SizedBox(height: 12), OutlinedButton(onPressed: onTap, child: Text(action!))],
        ]),
      );
}

// ============================================================ lịch sử
class _HistoryTab extends StatefulWidget {
  const _HistoryTab();
  @override
  State<_HistoryTab> createState() => _HistoryTabState();
}

class _HistoryTabState extends State<_HistoryTab> {
  late Future<List<HistoryItem>> _future = Api.instance.getHistory();

  String _fmt(DateTime? d) => d == null
      ? ''
      : '${d.day.toString().padLeft(2, '0')}/${d.month.toString().padLeft(2, '0')}/${d.year} ${d.hour.toString().padLeft(2, '0')}:${d.minute.toString().padLeft(2, '0')}';

  @override
  Widget build(BuildContext context) {
    return RefreshIndicator(
      onRefresh: () async => setState(() => _future = Api.instance.getHistory()),
      child: ListView(physics: const AlwaysScrollableScrollPhysics(), padding: const EdgeInsets.all(18), children: [
        const Text('Lịch sử làm bài', style: TextStyle(fontSize: 22, fontWeight: FontWeight.w800)),
        const SizedBox(height: 12),
        FutureBuilder<List<HistoryItem>>(
          future: _future,
          builder: (context, snap) {
            if (snap.connectionState != ConnectionState.done) return const Padding(padding: EdgeInsets.all(40), child: Center(child: CircularProgressIndicator()));
            if (snap.hasError) return _Message(icon: Icons.error_outline, text: snap.error.toString());
            if (snap.data!.isEmpty) return const _Message(icon: Icons.history_toggle_off, text: 'Bạn chưa làm bài thi nào.');
            return Column(
              children: snap.data!
                  .map((h) => InkWell(
                        borderRadius: BorderRadius.circular(18),
                        onTap: () => Navigator.of(context).push(MaterialPageRoute(builder: (_) => ResultScreen(attemptId: h.attemptId))),
                        child: Container(
                          margin: const EdgeInsets.only(bottom: 12),
                          padding: const EdgeInsets.all(16),
                          decoration: cardDecoration(),
                          child: Row(children: [
                            Expanded(
                              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                                Text(h.examName, style: const TextStyle(fontWeight: FontWeight.w800, fontSize: 16)),
                                const SizedBox(height: 4),
                                Text(_fmt(h.time), style: const TextStyle(color: AppColors.muted, fontSize: 12.5)),
                                const SizedBox(height: 4),
                                Text('Đúng ${h.correct}/${h.total} câu', style: const TextStyle(color: AppColors.ok, fontWeight: FontWeight.w600)),
                              ]),
                            ),
                            Column(children: [
                              Text('${h.score}', style: const TextStyle(fontSize: 26, fontWeight: FontWeight.w900, color: AppColors.primary)),
                              const Text('điểm', style: TextStyle(color: AppColors.muted, fontSize: 12)),
                            ]),
                          ]),
                        ),
                      ))
                  .toList(),
            );
          },
        ),
      ]),
    );
  }
}

// ============================================================ tài khoản
class _AccountTab extends StatelessWidget {
  const _AccountTab();
  @override
  Widget build(BuildContext context) {
    return ListView(padding: const EdgeInsets.all(18), children: [
      const Text('Tài khoản', style: TextStyle(fontSize: 22, fontWeight: FontWeight.w800)),
      const SizedBox(height: 16),
      Container(
        padding: const EdgeInsets.all(20),
        decoration: cardDecoration(),
        child: Row(children: [
          const CircleAvatar(radius: 30, backgroundColor: AppColors.primary, child: Icon(Icons.person, color: Colors.white, size: 34)),
          const SizedBox(width: 16),
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(Api.instance.fullName, style: const TextStyle(fontSize: 18, fontWeight: FontWeight.w800)),
              Text('@${Api.instance.userName}', style: const TextStyle(color: AppColors.muted)),
            ]),
          ),
        ]),
      ),
      const SizedBox(height: 14),
      Container(
        padding: const EdgeInsets.all(16),
        decoration: cardDecoration(),
        child: Row(children: [
          const Icon(Icons.dns_outlined, color: AppColors.primary),
          const SizedBox(width: 12),
          Expanded(child: Text('Máy chủ: ${Api.instance.baseUrl}', style: const TextStyle(color: AppColors.muted))),
        ]),
      ),
      const SizedBox(height: 20),
      OutlinedButton.icon(
        style: OutlinedButton.styleFrom(minimumSize: const Size.fromHeight(50), foregroundColor: AppColors.bad, side: const BorderSide(color: AppColors.bad)),
        onPressed: () async {
          await Api.instance.logout();
          if (context.mounted) {
            Navigator.of(context).pushAndRemoveUntil(MaterialPageRoute(builder: (_) => const LoginScreen()), (_) => false);
          }
        },
        icon: const Icon(Icons.logout),
        label: const Text('Đăng xuất'),
      ),
    ]);
  }
}
