(function ($) {
  var svc = abp.services.app.exam;
  function esc(s) { return $("<div>").text(s == null ? "" : s).html(); }

  function loadOverview() {
    svc.getOverview().done(function (items) {
      var $tb = $("#OverviewTable tbody").empty();
      if (!items.length) {
        $tb.append('<tr><td colspan="6" class="text-center text-muted py-4">Chưa có đề thi nào.</td></tr>');
        return;
      }
      items.forEach(function (e) {
        $tb.append("<tr" + (e.id === window.EXAM_ID ? ' class="table-primary"' : "") + "><td><b>" + esc(e.name) + "</b></td>" +
          '<td><span class="status-badge status-' + e.status + '">' + esc(e.statusText) + "</span></td>" +
          '<td class="text-center">' + e.attemptCount + '</td><td class="text-center">' + e.averageCorrect + "/" + e.totalQuestions + "</td>" +
          '<td class="text-center">' + e.averageScore + '</td><td class="text-right"><button class="btn btn-sm btn-primary btn-detail" data-id="' + e.id + '">Phân tích</button></td></tr>');
      });
    });
  }

  function loadDetail(id) {
    svc.getStatistics({ id: id }).done(function (s) {
      $("#DetailBox").show();
      $("#DetailTitle").text(s.name);
      function card(cls, icon, num, lbl) {
        return '<div class="col-6 col-lg-3 mb-3"><div class="stat-card ' + cls + '"><i class="fas ' + icon + '"></i><div class="num">' + num + '</div><div class="lbl">' + lbl + "</div></div></div>";
      }
      $("#DetailCards").html(
        card("bg-g1", "fa-users", s.attemptCount, "Lượt làm bài") +
        card("bg-g2", "fa-check", s.averageCorrect + "/" + s.totalQuestions, "Số câu đúng trung bình") +
        card("bg-g3", "fa-star", s.averageScore, "Điểm trung bình (5-495)") +
        card("bg-g4", "fa-arrows-up-down", s.minScore + " - " + s.maxScore, "Điểm thấp nhất - cao nhất"));
      var $tb = $("#WrongTable tbody").empty();
      if (!s.topWrongQuestions.length) {
        $tb.append('<tr><td colspan="8" class="text-center text-muted py-4">Chưa có dữ liệu làm sai (chưa có lượt thi nào hoặc chưa ai làm sai).</td></tr>');
      }
      s.topWrongQuestions.forEach(function (w, i) {
        var c = w.content.length > 120 ? w.content.substr(0, 120) + "..." : w.content;
        $tb.append("<tr><td>" + (i + 1) + "</td><td><b>" + w.number + "</b></td><td>Part " + w.partNumber + "</td><td>" + esc(c) + "</td>" +
          '<td class="text-center"><b>' + w.correctLabel + '</b></td><td class="text-center text-danger"><b>' + w.wrongCount + '</b></td><td class="text-center">' + w.skippedCount + "</td>" +
          '<td><div class="rate-bar"><span style="width:' + w.wrongRate + '%"></span></div><small>' + w.wrongRate + "% / " + w.totalAttempts + " lượt</small></td></tr>");
      });
      loadOverview();
      $("#DetailBox")[0].scrollIntoView({ behavior: "smooth" });
    });
  }

  $(document).on("click", ".btn-detail", function () { window.EXAM_ID = +$(this).data("id"); loadDetail(window.EXAM_ID); });
  loadOverview();
  if (window.EXAM_ID) loadDetail(window.EXAM_ID);
})(jQuery);
