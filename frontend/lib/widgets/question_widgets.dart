import 'package:material_ui/material_ui.dart';
import '../models/models.dart';
import '../theme.dart';
import 'html_view.dart';

/// Một "mục" của đề: Part 5 = một câu độc lập; Part 6/7 = bài đọc + các câu hỏi đi kèm.
class SectionView extends StatelessWidget {
  final PaperSection section;
  final bool review;
  final bool locked;
  final Map<int, GlobalKey> keys;
  final void Function(PaperQuestion q, PaperOption o)? onSelect;

  const SectionView({
    super.key,
    required this.section,
    required this.keys,
    this.review = false,
    this.locked = false,
    this.onSelect,
  });

  @override
  Widget build(BuildContext context) {
    final hasPassage = (section.passageHtml ?? '').isNotEmpty;
    return Container(
      margin: const EdgeInsets.only(bottom: 16),
      decoration: cardDecoration(),
      clipBehavior: Clip.antiAlias,
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        if (hasPassage) ...[
          Container(
            padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 10),
            color: const Color(0xFFEFF6FF),
            child: Text(section.groupTitle ?? '',
                style: const TextStyle(fontWeight: FontWeight.w800, color: AppColors.primaryDark)),
          ),
          Container(
            padding: const EdgeInsets.all(16),
            color: const Color(0xFFFFFEF7),
            child: HtmlView(section.passageHtml!),
          ),
          const Divider(height: 1),
        ],
        for (final q in section.questions)
          QuestionCard(
            key: keys.putIfAbsent(q.questionId, () => GlobalKey()),
            question: q,
            review: review,
            locked: locked,
            onSelect: onSelect,
          ),
      ]),
    );
  }
}

class QuestionCard extends StatelessWidget {
  final PaperQuestion question;
  final bool review;
  final bool locked;
  final void Function(PaperQuestion q, PaperOption o)? onSelect;

  const QuestionCard({super.key, required this.question, this.review = false, this.locked = false, this.onSelect});

  @override
  Widget build(BuildContext context) {
    final q = question;
    return Padding(
      padding: const EdgeInsets.fromLTRB(16, 14, 16, 14),
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Container(
            padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 3),
            decoration: BoxDecoration(color: AppColors.primary, borderRadius: BorderRadius.circular(8)),
            child: Text('${q.number}', style: const TextStyle(color: Colors.white, fontWeight: FontWeight.w800)),
          ),
          const SizedBox(width: 10),
          Expanded(
            child: Text(
              q.content.isEmpty ? 'Chọn đáp án cho chỗ trống (${q.number})' : q.content,
              style: TextStyle(
                fontSize: 15.5,
                height: 1.4,
                fontWeight: q.content.isEmpty ? FontWeight.w500 : FontWeight.w600,
                color: q.content.isEmpty ? AppColors.muted : AppColors.text,
              ),
            ),
          ),
          if (review)
            Icon(
              q.isCorrect == true
                  ? Icons.check_circle
                  : (q.selectedOptionId == null ? Icons.remove_circle_outline : Icons.cancel),
              color: q.isCorrect == true
                  ? AppColors.ok
                  : (q.selectedOptionId == null ? AppColors.muted : AppColors.bad),
            ),
        ]),
        const SizedBox(height: 10),
        for (final o in q.options) _option(o),
        if (review && q.hint.isNotEmpty)
          Container(
            margin: const EdgeInsets.only(top: 8),
            padding: const EdgeInsets.all(12),
            decoration: BoxDecoration(color: const Color(0xFFEFF6FF), borderRadius: BorderRadius.circular(12)),
            child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
              const Icon(Icons.lightbulb_outline, size: 18, color: AppColors.primary),
              const SizedBox(width: 8),
              Expanded(
                child: Text(q.hint, style: const TextStyle(fontSize: 13.5, color: Color(0xFF1E3A8A), height: 1.4)),
              ),
            ]),
          ),
      ]),
    );
  }

  Widget _option(PaperOption o) {
    final selected = question.selectedOptionId == o.id;
    Color border = const Color(0xFFE2E8F0);
    Color fill = Colors.white;
    Color badge = const Color(0xFFF1F5F9);
    Color badgeText = AppColors.muted;
    IconData? trailing;
    Color? trailingColor;
    bool strong = selected;

    if (review) {
      final isCorrect = o.id == question.correctOptionId;
      if (isCorrect) {
        border = AppColors.ok;
        fill = const Color(0xFFDCFCE7);
        badge = AppColors.ok;
        badgeText = Colors.white;
        trailing = Icons.check_circle;
        trailingColor = AppColors.ok;
        strong = true;
      } else if (selected) {
        border = AppColors.bad;
        fill = const Color(0xFFFEE2E2);
        badge = AppColors.bad;
        badgeText = Colors.white;
        trailing = Icons.cancel;
        trailingColor = AppColors.bad;
      }
    } else if (selected) {
      border = AppColors.primary;
      fill = const Color(0xFFEFF6FF);
      badge = AppColors.primary;
      badgeText = Colors.white;
      trailing = Icons.check_circle;
      trailingColor = AppColors.primary;
    }

    return Padding(
      padding: const EdgeInsets.only(bottom: 8),
      child: Material(
        color: fill,
        borderRadius: BorderRadius.circular(14),
        child: InkWell(
          borderRadius: BorderRadius.circular(14),
          onTap: (review || locked || onSelect == null) ? null : () => onSelect!(question, o),
          child: Container(
            padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 11),
            decoration: BoxDecoration(
              borderRadius: BorderRadius.circular(14),
              border: Border.all(color: border, width: strong ? 1.8 : 1),
            ),
            child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Container(
                width: 28,
                height: 28,
                alignment: Alignment.center,
                decoration: BoxDecoration(color: badge, shape: BoxShape.circle),
                child: Text(o.label, style: TextStyle(fontWeight: FontWeight.w800, color: badgeText)),
              ),
              const SizedBox(width: 12),
              Expanded(
                child: Padding(
                  padding: const EdgeInsets.only(top: 3),
                  child: Text(o.content, style: const TextStyle(fontSize: 15, height: 1.35)),
                ),
              ),
              if (trailing != null)
                Padding(
                  padding: const EdgeInsets.only(left: 6, top: 2),
                  child: Icon(trailing, size: 20, color: trailingColor),
                ),
            ]),
          ),
        ),
      ),
    );
  }
}
