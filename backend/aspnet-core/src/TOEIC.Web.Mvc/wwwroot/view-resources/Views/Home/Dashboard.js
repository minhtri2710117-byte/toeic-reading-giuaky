(function ($) {
  function esc(s) { return $("<div>").text(s == null ? "" : s).html(); }
  abp.services.app.exam.getOverview().done(function (items) {
    var total = items.length;
    var open = items.filter(function (e) { return e.status === 1; }).length;
    var attempts = items.reduce(function (a, e) { return a + e.attemptCount; }, 0);
    var withAttempts = items.filter(function (e) { return e.attemptCount > 0; });
    var avg = withAttempts.length ? Math.round(withAttempts.reduce(function (a, e) { return a + e.averageScore * e.attemptCount; }, 0) / attempts) : 0;
    function card(cls, icon, num, lbl) {
      return '<div class="col-6 col-lg-3 mb-3"><div class="stat-card ' + cls + '"><i class="fas ' + icon + '"></i><div class="num">' + num + '</div><div class="lbl">' + lbl + "</div></div></div>";
    }
    $("#HomeCards").html(card("bg-g1", "fa-file-alt", total, "Đề thi đã import") + card("bg-g2", "fa-play-circle", open, "Đề đang mở thi") +
      card("bg-g3", "fa-users", attempts, "Lượt làm bài") + card("bg-g4", "fa-star", avg, "Điểm trung bình (5-495)"));
    var $tb = $("#RecentTable tbody").empty();
    if (!items.length) $tb.append('<tr><td class="text-center text-muted py-4">Chưa có đề thi nào.</td></tr>');
    items.slice(0, 6).forEach(function (e) {
      $tb.append('<tr><td><a href="' + abp.appPath + "Exams/Details/" + e.id + '"><b>' + esc(e.name) + '</b></a></td><td><span class="status-badge status-' + e.status + '">' + esc(e.statusText) + '</span></td><td class="text-right text-muted">' + e.attemptCount + " lượt</td></tr>");
    });
  });
})(jQuery);
