// Các model ánh xạ JSON từ API backend (ABP: StudentExamAppService).

int _i(dynamic v) => v == null ? 0 : (v as num).toInt();

class ExamItem {
  final int id;
  final String name;
  final int durationMinutes;
  final int totalQuestions;
  final int attemptCount;
  final int? bestScore;
  final int? inProgressAttemptId;

  ExamItem.fromJson(Map<String, dynamic> j)
      : id = _i(j['id']),
        name = j['name'] ?? '',
        durationMinutes = _i(j['durationMinutes']),
        totalQuestions = _i(j['totalQuestions']),
        attemptCount = _i(j['myAttemptCount']),
        bestScore = j['myBestScore'] == null ? null : _i(j['myBestScore']),
        inProgressAttemptId =
            j['inProgressAttemptId'] == null ? null : _i(j['inProgressAttemptId']);
}

class PaperOption {
  final int id;
  final String label;
  final String content;
  PaperOption.fromJson(Map<String, dynamic> j)
      : id = _i(j['id']),
        label = j['label'] ?? '',
        content = j['content'] ?? '';
}

class PaperQuestion {
  final int questionId;
  final int number;
  final String content;
  final List<PaperOption> options;
  int? selectedOptionId;

  // chỉ có khi xem kết quả
  final int? correctOptionId;
  final String? correctLabel;
  final String? selectedLabel;
  final bool? isCorrect;
  final String hint;

  PaperQuestion.fromJson(Map<String, dynamic> j)
      : questionId = _i(j['questionId']),
        number = _i(j['number']),
        content = j['content'] ?? '',
        options = ((j['options'] ?? []) as List)
            .map((e) => PaperOption.fromJson(e as Map<String, dynamic>))
            .toList(),
        selectedOptionId =
            j['selectedOptionId'] == null ? null : _i(j['selectedOptionId']),
        correctOptionId =
            j['correctOptionId'] == null ? null : _i(j['correctOptionId']),
        correctLabel = j['correctLabel'],
        selectedLabel = j['selectedLabel'],
        isCorrect = j['isCorrect'],
        hint = j['hint'] ?? '';
}

class PaperSection {
  final String? groupTitle;
  final String? passageHtml;
  final List<PaperQuestion> questions;
  PaperSection._(this.groupTitle, this.passageHtml, this.questions);

  PaperSection.fromJson(Map<String, dynamic> j)
      : groupTitle = j['groupTitle'],
        passageHtml = j['passageHtml'],
        questions = ((j['questions'] ?? []) as List)
            .map((e) => PaperQuestion.fromJson(e as Map<String, dynamic>))
            .toList();

  /// Bản sao chỉ chứa các câu hỏi thỏa điều kiện (dùng cho bộ lọc ở màn hình xem lại).
  PaperSection filtered(bool Function(PaperQuestion q) test) =>
      PaperSection._(groupTitle, passageHtml, questions.where(test).toList());
}

class PaperPart {
  final int partNumber;
  final String directions;
  final List<PaperSection> sections;
  PaperPart.fromJson(Map<String, dynamic> j)
      : partNumber = _i(j['partNumber']),
        directions = j['directions'] ?? '',
        sections = ((j['sections'] ?? []) as List)
            .map((e) => PaperSection.fromJson(e as Map<String, dynamic>))
            .toList();
}

class AttemptPaper {
  final int attemptId;
  final int examId;
  final String examName;
  final int totalQuestions;
  final int durationSeconds;
  final int remainingSeconds;
  final List<PaperPart> parts;

  AttemptPaper.fromJson(Map<String, dynamic> j)
      : attemptId = _i(j['attemptId']),
        examId = _i(j['examId']),
        examName = j['examName'] ?? '',
        totalQuestions = _i(j['totalQuestions']),
        durationSeconds = _i(j['durationSeconds']),
        remainingSeconds = _i(j['remainingSeconds']),
        parts = ((j['parts'] ?? []) as List)
            .map((e) => PaperPart.fromJson(e as Map<String, dynamic>))
            .toList();

  Iterable<PaperQuestion> get allQuestions =>
      parts.expand((p) => p.sections).expand((s) => s.questions);
}

class AttemptResult {
  final int attemptId;
  final String examName;
  final int totalQuestions;
  final int correct;
  final int wrong;
  final int skipped;
  final int score;
  final int usedSeconds;
  final bool autoSubmitted;
  final AttemptPaper paper;

  AttemptResult.fromJson(Map<String, dynamic> j)
      : attemptId = _i(j['attemptId']),
        examName = j['examName'] ?? '',
        totalQuestions = _i(j['totalQuestions']),
        correct = _i(j['correctCount']),
        wrong = _i(j['wrongCount']),
        skipped = _i(j['skippedCount']),
        score = _i(j['score']),
        usedSeconds = _i(j['usedSeconds']),
        autoSubmitted = _i(j['status']) == 2,
        paper = AttemptPaper.fromJson(j['paper'] as Map<String, dynamic>);
}

class HistoryItem {
  final int attemptId;
  final String examName;
  final int correct;
  final int total;
  final int score;
  final DateTime? time;
  HistoryItem.fromJson(Map<String, dynamic> j)
      : attemptId = _i(j['attemptId']),
        examName = j['examName'] ?? '',
        correct = _i(j['correctCount']),
        total = _i(j['totalQuestions']),
        score = _i(j['score']),
        time = j['submitTime'] != null
            ? DateTime.tryParse(j['submitTime'] + (j['submitTime'].toString().endsWith('Z') ? '' : 'Z'))?.toLocal()
            : null;
}
