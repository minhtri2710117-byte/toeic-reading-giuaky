(function ($) {
  var examService = abp.services.app.exam;
  var $file = $("#ExamFile"), $btn = $("#UploadButton"), $drop = $("#DropZone");

  function esc(s) {
    return $("<div>").text(s == null ? "" : s).html();
  }

  function fmtDate(d) {
    return d ? moment(d).format("DD/MM/YYYY HH:mm") : "";
  }

  function setFile(f) {
    $("#FileName").text(f ? f.name : "");
    $btn.prop("disabled", !f);
  }

  $file.on("change", function () { setFile(this.files[0]); });
  $drop.on("dragover dragenter", function (e) { e.preventDefault(); $drop.addClass("drag"); })
       .on("dragleave drop", function (e) { e.preventDefault(); $drop.removeClass("drag"); })
       .on("drop", function (e) {
         var f = e.originalEvent.dataTransfer.files[0];
         if (f) { $file[0].files = e.originalEvent.dataTransfer.files; setFile(f); }
       });

  $btn.on("click", function () {
    var f = $file[0].files[0];
    if (!f) return;
    if (!/\.docx$/i.test(f.name)) {
      showResult({ success: false, errors: [{ line: 0, message: "Chỉ nhận file Word (.docx) đã gắn thẻ. File \"" + f.name + "\" không đúng định dạng. Hãy dùng file TOEIC_Reading_Test1_2380602324.docx (nút \"Tải file Word mẫu\"), không phải file PDF gốc." }] });
      return;
    }
    var fd = new FormData();
    fd.append("file", f);
    $btn.prop("disabled", true).html('<i class="fas fa-spinner fa-spin"></i> Đang kiểm tra file...');
    $.ajax({
      url: abp.appPath + "Exams/Import",
      type: "POST",
      data: fd,
      processData: false,
      contentType: false,
      headers: { "X-XSRF-TOKEN": abp.security.antiForgery.getToken(), "X-Requested-With": "XMLHttpRequest" }
    }).done(function (res) {
      var r = res && res.result !== undefined ? res.result : res;
      showResult(r);
      if (r.success) loadExams();
    }).fail(function (xhr) {
      var msg = (xhr.responseJSON && xhr.responseJSON.error && xhr.responseJSON.error.message) || "Không thể tải file lên.";
      showResult({ success: false, errors: [{ line: 0, message: msg }] });
    }).always(function () {
      $btn.prop("disabled", false).html('<i class="fas fa-upload"></i> Tải lên &amp; tạo đề thi');
    });
  });

  function showResult(r) {
    $("#TipCard").hide();
    var $card = $("#ResultCard").show();
    if (r.success) {
      $("#ResultTitle").html('<i class="fas fa-check-circle text-success"></i> Tạo đề thi thành công');
      $("#ResultBody").html(
        '<p class="mb-2"><b>' + esc(r.examName) + "</b></p>" +
        "<p class=\"mb-2\">Đã lưu <b>" + r.totalQuestions + "</b> câu hỏi (Part 5: " + r.part5Count + ", Part 6: " + r.part6Count + ", Part 7: " + r.part7Count + ").</p>" +
        '<a class="btn btn-success" href="' + abp.appPath + "Exams/Details/" + r.examId + '"><i class="fas fa-eye"></i> Xem trước đề thi</a>');
      abp.notify.success("Đã tạo đề thi từ file Word.");
    } else {
      var rows = (r.errors || []).map(function (e) {
        return "<tr><td class=\"text-center\">" + (e.line > 0 ? e.line : "-") + "</td><td class=\"text-center\">" + (e.questionNumber || "-") + "</td><td>" + esc(e.message) + "</td></tr>";
      }).join("");
      $("#ResultTitle").html('<i class="fas fa-times-circle text-danger"></i> File sai định dạng - đã hủy, chưa lưu gì vào CSDL');
      $("#ResultBody").html(
        '<div class="alert alert-danger py-2">Phát hiện <b>' + (r.errors || []).length + "</b> lỗi. Hãy sửa file Word rồi tải lại.</div>" +
        '<div style="max-height:360px;overflow:auto"><table class="table table-sm table-bordered err-table"><thead><tr><th style="width:70px">Đoạn</th><th style="width:70px">Câu</th><th>Lỗi</th></tr></thead><tbody>' + rows + "</tbody></table></div>" +
        '<div class="small text-muted mt-1">"Đoạn" là thứ tự đoạn văn/bảng trong file Word (tính từ đầu tài liệu).</div>');
    }
    $card[0].scrollIntoView({ behavior: "smooth", block: "nearest" });
  }

  function loadExams() {
    examService.getAll({ skipCount: 0, maxResultCount: 200 }).done(function (res) {
      var $tb = $("#ExamTable tbody").empty();
      if (!res.items.length) {
        $tb.append('<tr><td colspan="7" class="text-center text-muted py-4">Chưa có đề thi nào. Hãy tải lên file Word để bắt đầu.</td></tr>');
        return;
      }
      res.items.forEach(function (e) {
        var actions = '<a class="btn btn-sm btn-outline-primary" href="' + abp.appPath + "Exams/Details/" + e.id + '"><i class="fas fa-eye"></i> Xem / sửa</a> ';
        if (e.status === 1) actions += '<button class="btn btn-sm btn-warning act-close" data-id="' + e.id + '"><i class="fas fa-stop-circle"></i> Đóng ca thi</button> ';
        else actions += '<button class="btn btn-sm btn-success act-publish" data-id="' + e.id + '"><i class="fas fa-play-circle"></i> Xuất bản</button> ';
        actions += '<a class="btn btn-sm btn-outline-info" href="' + abp.appPath + "Exams/Statistics/" + e.id + '"><i class="fas fa-chart-bar"></i></a> ';
        if (e.status !== 1) actions += '<button class="btn btn-sm btn-outline-danger act-delete" data-id="' + e.id + '" data-name="' + esc(e.name) + '"><i class="fas fa-trash"></i></button>';
        $tb.append(
          "<tr><td><b>" + esc(e.name) + '</b><div class="small text-muted">' + esc(e.sourceFileName) + "</div></td>" +
          "<td>" + e.durationMinutes + " phút</td><td>" + e.totalQuestions + "</td>" +
          '<td><span class="status-badge status-' + e.status + '">' + esc(e.statusText) + "</span></td>" +
          "<td>" + e.attemptCount + "</td><td>" + fmtDate(e.creationTime) + "</td><td>" + actions + "</td></tr>");
      });
    });
  }

  $(document).on("click", ".act-publish", function () {
    var id = $(this).data("id");
    abp.message.confirm("Sau khi xuất bản, sinh viên sẽ nhìn thấy đề này trên ứng dụng và có thể bắt đầu thi. Bắt đầu cho phép thi?", "Xuất bản đề thi", function (ok) {
      if (!ok) return;
      examService.publish({ id: id }).done(function () { abp.notify.success("Đề thi đã được xuất bản."); loadExams(); });
    });
  });
  $(document).on("click", ".act-close", function () {
    var id = $(this).data("id");
    abp.message.confirm("Sinh viên sẽ không thể bắt đầu lượt thi mới với đề này. Đóng ca thi?", "Đóng ca thi", function (ok) {
      if (!ok) return;
      examService.close({ id: id }).done(function () { abp.notify.info("Đã đóng ca thi."); loadExams(); });
    });
  });
  $(document).on("click", ".act-delete", function () {
    var id = $(this).data("id"), name = $(this).data("name");
    abp.message.confirm('Xóa đề thi "' + name + '"?', "Xóa đề thi", function (ok) {
      if (!ok) return;
      examService.delete({ id: id }).done(function () { abp.notify.info("Đã xóa đề thi."); loadExams(); });
    });
  });
  $("#RefreshButton").on("click", loadExams);

  loadExams();
})(jQuery);
