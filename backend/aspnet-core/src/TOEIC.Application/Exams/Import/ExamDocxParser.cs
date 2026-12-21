using Abp.Dependency;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace TOEIC.Exams.Import;

/// <summary>
/// Đọc file Word (.docx) đề thi TOEIC Reading đã gắn bộ thẻ (Tags) dạng [MãSV_TÊNTHẺ].
/// Parser KHÔNG ghi gì vào CSDL: chỉ trả về cấu trúc đề + danh sách lỗi. Nếu có lỗi thì toàn bộ file bị từ chối.
/// </summary>
public class ExamDocxParser : ITransientDependency
{
    public const int Part5Count = 30;   // 101-130
    public const int Part6Count = 16;   // 131-146
    public const int Part7Count = 54;   // 147-200
    public const int FirstNumber = 101;

    private static readonly Regex TagRegex = new(@"^\[(?<sid>\d+)_(?<name>[A-Za-z0-9_]+)\]\s*(?<rest>.*)$", RegexOptions.Singleline | RegexOptions.Compiled);
    private static readonly Regex BlankSpanRegex = new("data-q=\"(?<n>\\d+)\"", RegexOptions.Compiled);
    private static readonly Regex BlankWrapRegex = new(@"(?:<strong>)?\[(?<sid>\d+)_BLANK_(?<n>\d+)\](?:</strong>)?", RegexOptions.Compiled);
        private static readonly Regex NumberRegex = new(@"^(?<n>\d+)\s*[\.\):]?\s*(?<rest>.*)$", RegexOptions.Singleline | RegexOptions.Compiled);
    private static readonly Regex AnswerRegex = new(@"^\(?(?<l>[A-Za-z])\)?\s*[\.\):]?\s*(?<rest>.*)$", RegexOptions.Singleline | RegexOptions.Compiled);
    private static readonly Regex GroupRegex = new(@"^Questions?\s+(?<a>\d+)\s*[-–—]\s*(?<b>\d+)\s+refers?\s+to\s+(?<t>.+)$", RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private enum Target { None, PartDirections, GroupTitle, Question, Answer, Hint, ExamTitle }

    public ParsedExam Parse(Stream stream, string studentCode)
    {
        var result = new ParsedExam();
        WordprocessingDocument doc;
        try
        {
            doc = WordprocessingDocument.Open(stream, false);
        }
        catch (Exception)
        {
            Error(result, 0, null, "File không phải là tài liệu Word (.docx) hợp lệ hoặc đã bị hỏng.");
            return result;
        }

        using (doc)
        {
            var body = doc.MainDocumentPart?.Document?.Body;
            if (body == null)
            {
                Error(result, 0, null, "File Word không có nội dung.");
                return result;
            }

            ParseBody(result, doc.MainDocumentPart, body, studentCode);
        }

        Validate(result);
        return result;
    }

    #region đọc file

    private void ParseBody(ParsedExam result, MainDocumentPart mainPart, Body body, string sid)
    {
        bool started = false, ended = false, inPassage = false;
        int line = 0;
        ParsedPart part = null;
        ParsedGroup group = null;
        ParsedQuestion question = null;
        ParsedOption answer = null;
        var target = Target.None;
        var passage = new List<string>();
        int passageLine = 0;

        void ClosePassage()
        {
            if (!inPassage) return;
            inPassage = false;
            if (group != null)
            {
                group.Html = BuildPassageHtml(passage);
                group.HasPassage = passage.Count > 0;
            }
            passage = new List<string>();
        }

        void Append(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            text = text.Trim();
            switch (target)
            {
                case Target.ExamTitle: result.Title = Join(result.Title, text); break;
                case Target.PartDirections: part.Directions = Join(part.Directions, text); break;
                case Target.GroupTitle: group.Title = Join(group.Title, text); break;
                case Target.Question: question.Content = Join(question.Content, text); break;
                case Target.Answer: answer.Content = Join(answer.Content, text); break;
                case Target.Hint: question.Hint = Join(question.Hint, text); break;
            }
        }

        foreach (var element in body.ChildElements)
        {
            if (element is not Paragraph && element is not Table) continue;
            line++;
            if (ended) break;

            if (element is Table table)
            {
                if (inPassage) passage.Add(TableHtml(result, mainPart, table));
                else if (started) Error(result, line, question?.Number, "Bảng chỉ được đặt bên trong vùng bài đọc (giữa thẻ PASSAGE và END_PASSAGE).");
                continue;
            }

            var para = (Paragraph)element;
            var text = PlainText(para).Trim();
            var tagMatch = TagRegex.Match(text);
            string name = tagMatch.Success ? tagMatch.Groups["name"].Value.ToUpperInvariant() : null;

            // Trước thẻ EXAM: bỏ qua mọi nội dung (trang giới thiệu, bảng từ điển thẻ...)
            if (!started)
            {
                if (tagMatch.Success && name == "EXAM" && tagMatch.Groups["sid"].Value == sid)
                {
                    started = true;
                    result.Title = tagMatch.Groups["rest"].Value.Trim();
                    target = Target.ExamTitle;
                }
                continue;
            }

            // ---- đang trong vùng bài đọc ----
            if (inPassage)
            {
                if (tagMatch.Success && name == "END_PASSAGE" && tagMatch.Groups["sid"].Value == sid)
                {
                    ClosePassage();
                    target = Target.None;
                    continue;
                }
                if (tagMatch.Success && !name.StartsWith("BLANK_", StringComparison.Ordinal))
                {
                    Error(result, passageLine, null, "Thiếu thẻ END_PASSAGE để kết thúc bài đọc bắt đầu ở đoạn này.");
                    ClosePassage();
                    // rơi xuống xử lý thẻ như bình thường
                }
                else
                {
                    var html = ParagraphHtml(result, mainPart, para);
                    if (html != null) passage.Add(html);
                    continue;
                }
            }

            if (string.IsNullOrWhiteSpace(text) && !HasImage(para)) continue;

            if (!tagMatch.Success)
            {
                if (target == Target.None) Error(result, line, question?.Number, "Nội dung không nằm trong thẻ nào (thiếu thẻ ở đầu đoạn): \"" + Cut(text) + "\"");
                else Append(text);
                continue;
            }

            if (tagMatch.Groups["sid"].Value != sid)
            {
                // báo lỗi nhưng vẫn xử lý thẻ như bình thường để không phát sinh thêm lỗi dây chuyền
                Error(result, line, question?.Number, $"Thẻ [{tagMatch.Groups["sid"].Value}_{tagMatch.Groups["name"].Value}] có mã sinh viên sai (phải là {sid}).");
            }

            string rest = tagMatch.Groups["rest"].Value.Trim();
            switch (name)
            {
                case "EXAM":
                    Error(result, line, null, "Thẻ EXAM xuất hiện nhiều hơn một lần.");
                    break;

                case "DURATION":
                    if (int.TryParse(rest, out var mins) && mins is >= 1 and <= 300) result.DurationMinutes = mins;
                    else Error(result, line, null, "Thẻ DURATION phải là số phút từ 1 đến 300.");
                    target = Target.None;
                    break;

                case "PART":
                {
                    question = null; answer = null; group = null;
                    var m = NumberRegex.Match(rest);
                    if (!m.Success || !int.TryParse(m.Groups["n"].Value, out var pn) || pn is < 5 or > 7)
                    {
                        Error(result, line, null, "Thẻ PART phải bắt đầu bằng số Part là 5, 6 hoặc 7. Ví dụ: [" + sid + "_PART] 5. Directions: ...");
                        part = new ParsedPart { Line = line, Number = 0 };
                    }
                    else
                    {
                        part = new ParsedPart { Line = line, Number = pn, Directions = m.Groups["rest"].Value.Trim() };
                    }
                    result.Parts.Add(part);
                    target = Target.PartDirections;
                    break;
                }

                case "SHUFFLE_Q":
                    if (part == null) Error(result, line, null, "Thẻ SHUFFLE_Q phải nằm sau thẻ PART.");
                    else part.ShuffleQuestions = true;
                    target = Target.None;
                    break;

                case "GROUP":
                {
                    question = null; answer = null;
                    if (part == null) { Error(result, line, null, "Thẻ GROUP phải nằm sau thẻ PART."); break; }
                    if (part.Number == 5) Error(result, line, null, "Part 5 là câu hỏi độc lập, không được dùng thẻ GROUP.");
                    var m = GroupRegex.Match(rest);
                    group = new ParsedGroup { Line = line };
                    if (m.Success)
                    {
                        group.From = int.Parse(m.Groups["a"].Value);
                        group.To = int.Parse(m.Groups["b"].Value);
                        group.Title = m.Groups["t"].Value.Trim();
                    }
                    else
                    {
                        Error(result, line, null, "Thẻ GROUP phải có dạng: \"Questions 131-134 refer to the following advertisement.\"");
                    }
                    part.Groups.Add(group);
                    target = Target.GroupTitle;
                    break;
                }

                case "PASSAGE":
                    if (group == null) { Error(result, line, null, "Thẻ PASSAGE phải nằm sau thẻ GROUP."); break; }
                    if (group.HasPassage) Error(result, line, null, "Nhóm câu hỏi này đã có bài đọc, không được khai báo PASSAGE lần nữa.");
                    inPassage = true;
                    passageLine = line;
                    passage = new List<string>();
                    target = Target.None;
                    break;

                case "END_PASSAGE":
                    Error(result, line, null, "Thẻ END_PASSAGE không có thẻ PASSAGE mở đầu.");
                    break;

                case "QUESTION":
                {
                    answer = null;
                    var m = NumberRegex.Match(rest);
                    question = new ParsedQuestion { Line = line };
                    if (!m.Success)
                    {
                        Error(result, line, null, "Thẻ QUESTION phải bắt đầu bằng số thứ tự câu. Ví dụ: [" + sid + "_QUESTION] 101. Nội dung...");
                    }
                    else
                    {
                        question.Number = int.Parse(m.Groups["n"].Value);
                        question.Content = m.Groups["rest"].Value.Trim();
                    }
                    if (part == null)
                    {
                        Error(result, line, question.Number, "Câu hỏi phải nằm sau một thẻ PART.");
                        target = Target.Question;
                        break;
                    }
                    if (part.Number == 5)
                    {
                        group = null;
                    }
                    else
                    {
                        if (group == null) Error(result, line, question.Number, $"Câu hỏi Part {part.Number} phải thuộc một nhóm bài đọc (thiếu thẻ GROUP/PASSAGE phía trên).");
                        else { question.Group = group; group.Questions.Add(question); }
                    }
                    part.Questions.Add(question);
                    target = Target.Question;
                    break;
                }

                case "ANSWER":
                {
                    if (question == null) { Error(result, line, null, "Thẻ ANSWER phải nằm sau thẻ QUESTION."); break; }
                    var m = AnswerRegex.Match(rest);
                    if (!m.Success)
                    {
                        Error(result, line, question.Number, "Thẻ ANSWER phải bắt đầu bằng chữ cái đáp án. Ví dụ: (A) nội dung.");
                        answer = new ParsedOption { Label = "?", Content = rest };
                    }
                    else
                    {
                        answer = new ParsedOption { Label = m.Groups["l"].Value.ToUpperInvariant(), Content = m.Groups["rest"].Value.Trim() };
                    }
                    question.Options.Add(answer);
                    target = Target.Answer;
                    break;
                }

                case "SHUFFLE_A":
                    if (question == null) Error(result, line, null, "Thẻ SHUFFLE_A phải nằm sau thẻ QUESTION.");
                    else question.ShuffleOptions = true;
                    target = Target.None;
                    break;

                case "CORRECT":
                    if (question == null) { Error(result, line, null, "Thẻ CORRECT phải nằm sau thẻ QUESTION."); break; }
                    if (question.Correct != null) Error(result, line, question.Number, "Câu hỏi có nhiều hơn một thẻ CORRECT.");
                    question.Correct = rest.Trim('(', ')', ' ', '.').ToUpperInvariant();
                    target = Target.None;
                    break;

                case "HINT":
                    if (question == null) { Error(result, line, null, "Thẻ HINT phải nằm sau thẻ QUESTION."); break; }
                    question.Hint = rest;
                    target = Target.Hint;
                    break;

                case "END_EXAM":
                    ended = true;
                    break;

                default:
                    if (name.StartsWith("BLANK_", StringComparison.Ordinal))
                        Error(result, line, question?.Number, "Thẻ " + name + " chỉ được dùng bên trong bài đọc (giữa PASSAGE và END_PASSAGE).");
                    else
                        Error(result, line, question?.Number, "Thẻ không được định nghĩa: [" + sid + "_" + tagMatch.Groups["name"].Value + "]");
                    break;
            }
        }

        if (inPassage)
        {
            Error(result, passageLine, null, "Thiếu thẻ END_PASSAGE ở cuối bài đọc.");
            ClosePassage();
        }

        if (!started) Error(result, 0, null, "Không tìm thấy thẻ [" + sid + "_EXAM] mở đầu đề thi. Hãy kiểm tra mã sinh viên trong thẻ.");
        else if (!ended) Error(result, 0, null, "Thiếu thẻ [" + sid + "_END_EXAM] ở cuối đề thi.");
    }

    #endregion

    #region kiểm tra nội dung

    private void Validate(ParsedExam r)
    {
        if (!r.Parts.Any() && !r.Errors.Any(e => e.Line == 0)) Error(r, 0, null, "Đề thi chưa có Part nào.");
        if (r.Parts.Any() || r.Errors.Count == 0)
        {
            if (string.IsNullOrWhiteSpace(r.Title)) Error(r, 0, null, "Thẻ EXAM chưa có tên đề thi.");
            else if (r.Title.Length > Exam.MaxNameLength) Error(r, 0, null, $"Tên đề thi quá dài (tối đa {Exam.MaxNameLength} ký tự).");
        }

        // Part 5, 6, 7 đúng thứ tự, mỗi Part một lần
        var numbers = r.Parts.Select(p => p.Number).Where(n => n != 0).ToList();
        if (r.Parts.Count > 0 && !numbers.SequenceEqual(new[] { 5, 6, 7 }))
        {
            Error(r, 0, null, "Đề thi phải có đủ Part 5, Part 6, Part 7 theo đúng thứ tự (hiện có: " + (numbers.Count == 0 ? "không có" : string.Join(", ", numbers)) + ").");
        }

        var expectedCounts = new Dictionary<int, int> { [5] = Part5Count, [6] = Part6Count, [7] = Part7Count };
        var all = new List<ParsedQuestion>();
        foreach (var part in r.Parts)
        {
            if (part.Number != 0 && expectedCounts.TryGetValue(part.Number, out var expected) && part.Questions.Count != expected)
            {
                Error(r, part.Line, null, $"Part {part.Number} phải có {expected} câu, hiện có {part.Questions.Count} câu.");
            }
            all.AddRange(part.Questions);
        }

        // Số thứ tự câu liên tục 101..200, không trùng
        int expectedNo = FirstNumber;
        var seen = new HashSet<int>();
        foreach (var q in all)
        {
            if (q.Number == 0) { expectedNo++; continue; }
            if (!seen.Add(q.Number)) Error(r, q.Line, q.Number, $"Số thứ tự câu {q.Number} bị trùng.");
            else if (q.Number != expectedNo) Error(r, q.Line, q.Number, $"Sai số thứ tự câu: ở vị trí này phải là câu {expectedNo} nhưng file ghi {q.Number}.");
            expectedNo = q.Number + 1;
        }

        // từng câu hỏi
        foreach (var part in r.Parts)
        {
            foreach (var q in part.Questions)
            {
                if (q.Number == 0) continue;
                bool contentRequired = part.Number != 6;
                if (contentRequired && string.IsNullOrWhiteSpace(q.Content)) Error(r, q.Line, q.Number, "Câu hỏi không có nội dung.");

                var labels = q.Options.Select(o => o.Label).ToList();
                if (q.Options.Count == 0) Error(r, q.Line, q.Number, "Câu hỏi không có đáp án nào (thiếu thẻ ANSWER).");
                else if (q.Options.Count != 4 || !labels.SequenceEqual(new[] { "A", "B", "C", "D" }))
                {
                    Error(r, q.Line, q.Number, "Câu hỏi phải có đúng 4 đáp án (A), (B), (C), (D) theo thứ tự; hiện có: " + string.Join(", ", labels.Select(l => "(" + l + ")")) + ".");
                }
                foreach (var o in q.Options.Where(o => string.IsNullOrWhiteSpace(o.Content)))
                    Error(r, q.Line, q.Number, $"Đáp án ({o.Label}) không có nội dung.");

                var dupOpt = q.Options.Where(o => !string.IsNullOrWhiteSpace(o.Content)).GroupBy(o => Normalize(o.Content)).FirstOrDefault(g => g.Count() > 1);
                if (dupOpt != null) Error(r, q.Line, q.Number, "Có hai đáp án trùng nội dung: " + string.Join(" và ", dupOpt.Select(o => "(" + o.Label + ")")) + ".");

                if (string.IsNullOrEmpty(q.Correct)) Error(r, q.Line, q.Number, "Thiếu đáp án đúng (thẻ CORRECT).");
                else if (q.Correct is not ("A" or "B" or "C" or "D")) Error(r, q.Line, q.Number, $"Đáp án đúng \"{q.Correct}\" không hợp lệ, chỉ được là A, B, C hoặc D.");
            }
        }

        // trùng lặp câu hỏi: cùng nội dung VÀ cùng bộ đáp án (hoặc cùng nội dung trong một bài đọc).
        // (TOEIC thật có những câu hỏi chung chung như "What is the purpose of the e-mail?" lặp lại ở các bài đọc khác nhau
        //  nhưng đáp án khác nhau - đó không phải là trùng lặp.)
        string OptionsKey(ParsedQuestion q) => string.Join("|", q.Options.Select(o => Normalize(o.Content)).OrderBy(x => x));
        var byContent = all.Where(q => q.Number != 0 && !string.IsNullOrWhiteSpace(q.Content))
            .GroupBy(q => Normalize(q.Content) + "##" + OptionsKey(q)).Where(g => g.Count() > 1);
        foreach (var g in byContent)
        {
            var nums = g.Select(q => q.Number).ToList();
            Error(r, g.Skip(1).First().Line, nums[1], "Nội dung câu hỏi (và đáp án) bị trùng lặp giữa các câu: " + string.Join(", ", nums) + ".");
        }
        foreach (var grp in r.Parts.SelectMany(p => p.Groups))
        {
            var sameInGroup = grp.Questions.Where(q => q.Number != 0 && !string.IsNullOrWhiteSpace(q.Content)).GroupBy(q => Normalize(q.Content)).Where(g => g.Count() > 1);
            foreach (var g in sameInGroup)
            {
                var nums = g.Select(q => q.Number).ToList();
                if (byContent.Any(b => b.Select(q => q.Number).Intersect(nums).Count() > 1)) continue;   // đã báo ở trên
                Error(r, g.Skip(1).First().Line, nums[1], "Hai câu trong cùng một bài đọc có nội dung giống nhau: " + string.Join(", ", nums) + ".");
            }
        }

        // nhóm bài đọc
        foreach (var part in r.Parts.Where(p => p.Number is 6 or 7))
        {
            foreach (var g in part.Groups)
            {
                if (g.Questions.Count == 0) { Error(r, g.Line, null, "Nhóm bài đọc không có câu hỏi nào."); continue; }
                if (!g.HasPassage || string.IsNullOrWhiteSpace(StripTags(g.Html))) Error(r, g.Line, g.From, "Nhóm câu hỏi thiếu nội dung bài đọc (thẻ PASSAGE trống).");
                var qn = g.Questions.Select(q => q.Number).Where(n => n != 0).ToList();
                if (g.From != 0 && qn.Count > 0 && (qn.First() != g.From || qn.Last() != g.To || qn.Count != g.To - g.From + 1))
                    Error(r, g.Line, g.From, $"Thẻ GROUP ghi câu {g.From}-{g.To} nhưng các câu hỏi thực tế là {qn.First()}-{qn.Last()} ({qn.Count} câu).");

                if (part.Number == 6)
                {
                    var blanks = BlankSpanRegex.Matches(g.Html ?? "").Select(m => int.Parse(m.Groups["n"].Value)).ToList();
                    foreach (var n in qn.Where(n => !blanks.Contains(n)))
                        Error(r, g.Line, n, $"Part 6: bài đọc thiếu chỗ trống cho câu {n} (thẻ BLANK_{n}).");
                    foreach (var n in blanks.Where(n => !qn.Contains(n)).Distinct())
                        Error(r, g.Line, n, $"Part 6: bài đọc có chỗ trống BLANK_{n} nhưng nhóm không có câu {n}.");
                }
            }
        }
    }

    #endregion

    #region HTML bài đọc

    private static string BuildPassageHtml(List<string> items)
    {
        var sb = new StringBuilder();
        bool inList = false;
        foreach (var it in items)
        {
            bool isLi = it.StartsWith("<li>", StringComparison.Ordinal);
            if (isLi && !inList) { sb.Append("<ul>"); inList = true; }
            if (!isLi && inList) { sb.Append("</ul>"); inList = false; }
            sb.Append(it);
        }
        if (inList) sb.Append("</ul>");
        return sb.ToString();
    }

    private static string ParagraphHtml(ParsedExam result, MainDocumentPart main, Paragraph para)
    {
        var sb = new StringBuilder();
        foreach (var run in para.Descendants<Run>())
        {
            bool bold = run.RunProperties?.Bold != null && (run.RunProperties.Bold.Val == null || run.RunProperties.Bold.Val.Value);
            bool italic = run.RunProperties?.Italic != null && (run.RunProperties.Italic.Val == null || run.RunProperties.Italic.Val.Value);
            var txt = new StringBuilder();
            foreach (var child in run.ChildElements)
            {
                if (child is Text t) txt.Append(t.Text);
                else if (child is TabChar) txt.Append(' ');
                else if (child is Break) txt.Append('\n');
            }
            var s = Esc(txt.ToString()).Replace("\n", "<br/>");
            if (s.Length > 0)
            {
                if (bold) s = "<strong>" + s + "</strong>";
                if (italic) s = "<em>" + s + "</em>";
                sb.Append(s);
            }
            foreach (var blip in run.Descendants<DocumentFormat.OpenXml.Drawing.Blip>())
            {
                var img = SaveImage(result, main, blip);
                if (img != null) sb.Append(img);
            }
        }

        var html = sb.ToString();
        if (string.IsNullOrWhiteSpace(StripTags(html)) && !html.Contains("<img", StringComparison.Ordinal)) return null;

        // Thẻ chỗ trống -> <span class="blank">
        html = BlankWrapRegex.Replace(html, m => $"<span class=\"blank\" data-q=\"{m.Groups["n"].Value}\"></span>");

        var plain = PlainText(para).TrimStart();
        if (plain.StartsWith("•", StringComparison.Ordinal) || plain.StartsWith("- ", StringComparison.Ordinal))
        {
            html = Regex.Replace(html, @"^(<strong>|<em>)*\s*[•\-]\s*", "");
            return "<li>" + html + "</li>";
        }
        return "<p>" + html + "</p>";
    }

    private static string TableHtml(ParsedExam result, MainDocumentPart main, Table table)
    {
        var sb = new StringBuilder("<table class=\"exam-table\">");
        bool first = true;
        foreach (var row in table.Elements<TableRow>())
        {
            var cells = row.Elements<TableCell>().ToList();
            bool header = first && cells.Count > 0 && cells.All(c => c.Descendants<Run>().Any() && c.Descendants<Run>().All(rn => rn.RunProperties?.Bold != null));
            sb.Append("<tr>");
            foreach (var cell in cells)
            {
                var inner = string.Join("<br/>", cell.Elements<Paragraph>().Select(p => ParagraphHtml(result, main, p)).Where(h => h != null)
                    .Select(h => Regex.Replace(h, @"^<(p|li)>|</(p|li)>$", "")));
                sb.Append(header ? "<th>" : "<td>").Append(inner).Append(header ? "</th>" : "</td>");
            }
            sb.Append("</tr>");
            first = false;
        }
        return sb.Append("</table>").ToString();
    }

    private static string SaveImage(ParsedExam result, MainDocumentPart main, DocumentFormat.OpenXml.Drawing.Blip blip)
    {
        try
        {
            var id = blip.Embed?.Value;
            if (id == null) return null;
            if (main.GetPartById(id) is not ImagePart ip) return null;
            using var ms = new MemoryStream();
            using (var s = ip.GetStream()) s.CopyTo(ms);
            var ext = ip.ContentType switch
            {
                "image/jpeg" => ".jpg",
                "image/gif" => ".gif",
                "image/bmp" => ".bmp",
                _ => ".png"
            };
            var token = "__IMG_" + (result.Images.Count + 1) + "__";
            result.Images.Add(new ParsedImage { Token = token, Bytes = ms.ToArray(), Extension = ext });
            return $"<img class=\"exam-img\" src=\"{token}\" />";
        }
        catch
        {
            return null;
        }
    }

    private static bool HasImage(Paragraph p) => p.Descendants<DocumentFormat.OpenXml.Drawing.Blip>().Any();

    #endregion

    #region tiện ích

    private static string PlainText(Paragraph p)
    {
        var sb = new StringBuilder();
        foreach (var run in p.Descendants<Run>())
        {
            foreach (var child in run.ChildElements)
            {
                if (child is Text t) sb.Append(t.Text);
                else if (child is TabChar) sb.Append(' ');
                else if (child is Break) sb.Append(' ');
            }
        }
        return sb.ToString();
    }

    private static string Esc(string t) => t.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    private static string Join(string a, string b) => string.IsNullOrEmpty(a) ? b : a + " " + b;
    private static string Cut(string s) => s.Length > 60 ? s.Substring(0, 60) + "..." : s;
    private static string Normalize(string s) => Regex.Replace(s ?? "", @"\s+", " ").Trim().ToLowerInvariant();
    private static string StripTags(string html) => Regex.Replace(html ?? "", "<[^>]+>", " ").Trim();

    private static void Error(ParsedExam r, int line, int? qn, string message)
    {
        r.Errors.Add(new ImportError { Line = line, QuestionNumber = qn == 0 ? null : qn, Message = message });
    }

    #endregion
}
