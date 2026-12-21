(function ($) {
  var svc = abp.services.app.exam;
  var exam = null, activePart = 5, query = "";
  var editor = {};

  function esc(s) { return $("<div>").text(s == null ? "" : s).html(); }
  function hl(s) {
    var t = esc(s);
    if (!query) return t;
    var q = query.replace(/[.*+?^${}()|[\]\\]/g, "\\$&");
    return t.replace(new RegExp("(" + esc(q) + ")", "ig"), "<mark class=\"hl\">$1</mark>");
  }
  function modal(id) { return bootstrap.Modal.getOrCreateInstance(document.getElementById(id)); }
  function editable() { return exam.status !== 1; }

  function load() {
    svc.get({ id: window.EXAM_ID }).done(function (res) {
      exam = res;
      render();
    });
  }

  function render() {
    $("#ExamName").text(exam.name);
    $("#ExamMeta").html(
      exam.totalQuestions + " câu hỏi &middot; " + exam.durationMinutes + " phút &middot; " +
      '<span class="status-badge status-' + exam.status + '">' + esc(exam.statusText) + "</span> &middot; " +
      exam.attemptCount + " lượt thi");
    var a = '<a class="btn btn-light btn-sm" href="' + abp.appPath + 'Exams"><i class="fas fa-arrow-left"></i> Danh sách</a> ';
    if (editable()) a += '<button class="btn btn-light btn-sm" id="BtnInfo"><i class="fas fa-pen"></i> Sửa thông tin</button> ';
    if (exam.status === 1) a += '<button class="btn btn-warning btn-sm" id="BtnClose"><i class="fas fa-stop-circle"></i> Đóng ca thi</button> ';
    else a += '<button class="btn btn-success btn-sm" id="BtnPublish"><i class="fas fa-play-circle"></i> Xuất bản / cho phép thi</button> ';
    a += '<a class="btn btn-info btn-sm" href="' + abp.appPath + "Exams/Statistics/" + exam.id + '"><i class="fas fa-chart-bar"></i> Thống kê</a>';
    $("#ExamActions").html(a);
    $("#ReadonlyNote").toggle(!editable());

    var tabs = exam.parts.map(function (p) {
      return '<button class="part-tab' + (p.partNumber === activePart ? " active" : "") + '" data-part="' + p.partNumber + '">Part ' + p.partNumber + " (" + p.questionCount + " câu)</button>";
    }).join("");
    $("#PartTabs").html(tabs);
    renderPart();
  }

  function matches(q, passage) {
    if (!query) return true;
    var s = (q.content + " " + q.hint + " " + q.options.map(function (o) { return o.content; }).join(" ") + " " + (passage || "")).toLowerCase();
    return s.indexOf(query.toLowerCase()) >= 0;
  }

  function renderQuestion(q, part) {
    var h = '<div class="q-item"><div class="q-head"><span class="q-num">' + q.number + "</span>";
    var content = q.content ? hl(q.content) : '<i class="text-muted">(chỗ trống trong bài đọc)</i>';
    h += '<div class="q-text">' + content + (q.shuffleOptions ? '<span class="flag"><i class="fas fa-random"></i> hoán vị đáp án</span>' : "") + "</div>";
    if (editable()) h += '<button class="btn btn-sm btn-outline-secondary btn-edit-q" data-id="' + q.id + '"><i class="fas fa-pen"></i> Sửa</button>';
    h += "</div>";
    q.options.forEach(function (o) {
      h += '<div class="opt' + (o.label === q.correctLabel ? " correct" : "") + '"><span class="lb">(' + o.label + ")</span><span>" + hl(o.content) + "</span></div>";
    });
    if (q.hint) h += '<div class="hint"><i class="fas fa-lightbulb"></i> ' + hl(q.hint) + "</div>";
    return h + "</div>";
  }

  function renderPart() {
    var part = exam.parts.filter(function (p) { return p.partNumber === activePart; })[0];
    if (!part) { $("#PartContent").empty(); return; }
    var h = '<div class="directions"><b>Part ' + part.partNumber + ".</b> " + esc(part.directions) +
      (part.shuffleQuestions ? ' <span class="flag"><i class="fas fa-random"></i> hoán vị ' + (part.partNumber === 5 ? "câu hỏi" : "bài đọc") + "</span>" : "") +
      (editable() ? ' <button class="btn btn-xs btn-link btn-edit-part" data-part="' + part.partNumber + '"><i class="fas fa-pen"></i> sửa</button>' : "") + "</div>";
    var count = 0;
    part.sections.forEach(function (s) {
      var vis = s.questions.filter(function (q) { return matches(q, s.passageHtml); });
      if (!vis.length) return;
      count += vis.length;
      h += '<div class="section-card">';
      if (s.groupId) {
        h += '<div class="section-head"><span>Questions ' + s.fromNumber + "-" + s.toNumber + " refer to " + esc(s.title) + "</span>" +
          (editable() ? '<button class="btn btn-sm btn-outline-secondary btn-edit-group" data-id="' + s.groupId + '"><i class="fas fa-pen"></i> Sửa bài đọc</button>' : "") + "</div>" +
          '<div class="passage">' + s.passageHtml + "</div>";
      }
      vis.forEach(function (q) { h += renderQuestion(q, part); });
      h += "</div>";
    });
    if (!count) h += '<div class="text-center text-muted py-5">Không có câu hỏi phù hợp.</div>';
    $("#PartContent").html(h);
  }

  function findQuestion(id) {
    for (var i = 0; i < exam.parts.length; i++)
      for (var j = 0; j < exam.parts[i].sections.length; j++) {
        var qs = exam.parts[i].sections[j].questions;
        for (var k = 0; k < qs.length; k++) if (qs[k].id === id) return { q: qs[k], part: exam.parts[i] };
      }
  }
  function findGroup(id) {
    for (var i = 0; i < exam.parts.length; i++)
      for (var j = 0; j < exam.parts[i].sections.length; j++)
        if (exam.parts[i].sections[j].groupId === id) return { s: exam.parts[i].sections[j], part: exam.parts[i] };
  }

  $(document).on("click", ".part-tab", function () { activePart = +$(this).data("part"); render(); });
  var timer;
  $("#SearchBox").on("input", function () { var v = this.value; clearTimeout(timer); timer = setTimeout(function () { query = v.trim(); renderPart(); }, 200); });

  // ---- thông tin đề
  $(document).on("click", "#BtnInfo", function () { $("#InfoName").val(exam.name); $("#InfoDuration").val(exam.durationMinutes); modal("InfoModal").show(); });
  $("#InfoSave").on("click", function () {
    svc.updateInfo({ id: exam.id, name: $("#InfoName").val(), durationMinutes: +$("#InfoDuration").val() }).done(function () {
      modal("InfoModal").hide(); abp.notify.success("Đã lưu."); load();
    });
  });

  // ---- Part
  $(document).on("click", ".btn-edit-part", function () {
    var p = exam.parts.filter(function (x) { return x.partNumber === +$(this).data("part"); }.bind(this))[0];
    editor.part = p;
    $("#PartModalTitle").text("Sửa Part " + p.partNumber);
    $("#PartDirections").val(p.directions); $("#PartShuffle").prop("checked", p.shuffleQuestions);
    modal("PartModal").show();
  });
  $("#PartSave").on("click", function () {
    svc.updatePart({ id: editor.part.id, directions: $("#PartDirections").val(), shuffleQuestions: $("#PartShuffle").is(":checked") }).done(function () {
      modal("PartModal").hide(); abp.notify.success("Đã lưu."); load();
    });
  });

  // ---- bài đọc
  $(document).on("click", ".btn-edit-group", function () {
    var g = findGroup(+$(this).data("id"));
    editor.group = g;
    $("#GroupTitle").val(g.s.title);
    $("#GroupHtml").val((g.s.passageHtml || "").replace(/<span class="blank">\((\d+)\) ______<\/span>/g, "[[$1]]"));
    modal("GroupModal").show();
  });
  $("#GroupSave").on("click", function () {
    svc.updateGroup({ id: editor.group.s.groupId, title: $("#GroupTitle").val(), passageHtml: $("#GroupHtml").val() }).done(function () {
      modal("GroupModal").hide(); abp.notify.success("Đã lưu bài đọc."); load();
    });
  });

  // ---- câu hỏi
  $(document).on("click", ".btn-edit-q", function () {
    var f = findQuestion(+$(this).data("id"));
    editor.q = f.q;
    $("#QuestionModalTitle").text("Sửa câu " + f.q.number + " (Part " + f.part.partNumber + ")");
    $("#QContent").val(f.q.content).prop("placeholder", f.part.partNumber === 6 ? "Part 6: có thể để trống (chỉ có số thứ tự)" : "");
    $("#QHint").val(f.q.hint); $("#QShuffle").prop("checked", f.q.shuffleOptions);
    var h = "";
    f.q.options.forEach(function (o) {
      h += '<div class="input-group mb-2"><div class="input-group-prepend"><div class="input-group-text">' +
        '<input type="radio" name="QCorrect" value="' + o.label + '"' + (o.label === f.q.correctLabel ? " checked" : "") + " />&nbsp;<b>" + o.label + "</b></div></div>" +
        '<input class="form-control q-opt" data-id="' + o.id + '" spellcheck="true" value="' + esc(o.content).replace(/"/g, "&quot;") + '" /></div>';
    });
    $("#QOptions").html(h);
    modal("QuestionModal").show();
  });
  $("#QSave").on("click", function () {
    var opts = $(".q-opt").map(function () { return { id: +$(this).data("id"), content: $(this).val() }; }).get();
    svc.updateQuestion({
      id: editor.q.id, content: $("#QContent").val(), hint: $("#QHint").val(),
      correctLabel: $("input[name=QCorrect]:checked").val(), shuffleOptions: $("#QShuffle").is(":checked"), options: opts
    }).done(function () { modal("QuestionModal").hide(); abp.notify.success("Đã lưu câu hỏi."); load(); });
  });

  // ---- xuất bản
  $(document).on("click", "#BtnPublish", function () {
    abp.message.confirm("Sau khi xuất bản, sinh viên sẽ thấy đề này trên ứng dụng và có thể bắt đầu thi. Bắt đầu cho phép thi?", "Xuất bản đề thi", function (ok) {
      if (ok) svc.publish({ id: exam.id }).done(function () { abp.notify.success("Đề thi đã được xuất bản."); load(); });
    });
  });
  $(document).on("click", "#BtnClose", function () {
    abp.message.confirm("Đóng ca thi: sinh viên không thể bắt đầu lượt thi mới.", "Đóng ca thi", function (ok) {
      if (ok) svc.close({ id: exam.id }).done(function () { abp.notify.info("Đã đóng ca thi."); load(); });
    });
  });

  load();
})(jQuery);
