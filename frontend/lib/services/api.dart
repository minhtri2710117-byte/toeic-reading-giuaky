import 'dart:convert';
import 'package:http/http.dart' as http;
import 'package:shared_preferences/shared_preferences.dart';
import '../models/models.dart';

class ApiException implements Exception {
  final String message;
  final bool unauthorized;
  ApiException(this.message, {this.unauthorized = false});
  @override
  String toString() => message;
}

/// Gọi API backend ASP.NET Boilerplate. Mọi phản hồi có dạng { result, success, error }.
class Api {
  Api._();
  static final Api instance = Api._();

  /// 10.0.2.2 = địa chỉ máy tính chủ nhìn từ máy ảo Android.
  static const defaultBaseUrl = 'http://10.0.2.2:5000';

  String baseUrl = defaultBaseUrl;
  String? token;
  String userName = '';
  String fullName = '';

  Future<void> load() async {
    final p = await SharedPreferences.getInstance();
    baseUrl = p.getString('baseUrl') ?? defaultBaseUrl;
    token = p.getString('token');
    userName = p.getString('userName') ?? '';
    fullName = p.getString('fullName') ?? '';
  }

  Future<void> setBaseUrl(String url) async {
    baseUrl = url.trim().replaceAll(RegExp(r'/+$'), '');
    final p = await SharedPreferences.getInstance();
    await p.setString('baseUrl', baseUrl);
  }

  Future<void> logout() async {
    token = null;
    final p = await SharedPreferences.getInstance();
    await p.remove('token');
  }

  Map<String, String> get _headers => {
        'Content-Type': 'application/json',
        'Accept': 'application/json',
        if (token != null) 'Authorization': 'Bearer $token',
      };

  Uri _uri(String path, [Map<String, String>? q]) =>
      Uri.parse('$baseUrl$path').replace(queryParameters: q);

  dynamic _unwrap(http.Response r) {
    Map<String, dynamic>? body;
    try {
      body = jsonDecode(utf8.decode(r.bodyBytes)) as Map<String, dynamic>;
    } catch (_) {}
    if (r.statusCode == 401) {
      throw ApiException('Phiên đăng nhập đã hết hạn, vui lòng đăng nhập lại.', unauthorized: true);
    }
    if (body == null) throw ApiException('Máy chủ trả về dữ liệu không hợp lệ (${r.statusCode}).');
    if (body['success'] == false || r.statusCode >= 400) {
      final err = body['error'];
      var msg = err is Map ? (err['message'] ?? 'Có lỗi xảy ra') : 'Có lỗi xảy ra';
      if (err is Map && err['validationErrors'] is List && (err['validationErrors'] as List).isNotEmpty) {
        msg = (err['validationErrors'] as List).map((e) => e['message']).join('\n');
      }
      throw ApiException(msg.toString());
    }
    return body['result'];
  }

  Future<dynamic> _get(String path, [Map<String, String>? q]) async {
    try {
      return _unwrap(await http.get(_uri(path, q), headers: _headers).timeout(const Duration(seconds: 20)));
    } on ApiException {
      rethrow;
    } catch (e) {
      throw ApiException('Không kết nối được máy chủ ($baseUrl). Hãy kiểm tra backend đang chạy.');
    }
  }

  Future<dynamic> _post(String path, Object body) async {
    try {
      return _unwrap(await http
          .post(_uri(path), headers: _headers, body: jsonEncode(body))
          .timeout(const Duration(seconds: 30)));
    } on ApiException {
      rethrow;
    } catch (e) {
      throw ApiException('Không kết nối được máy chủ ($baseUrl). Hãy kiểm tra backend đang chạy.');
    }
  }

  // ---------------- tài khoản
  Future<void> login(String user, String pass) async {
    final res = await _post('/api/TokenAuth/Authenticate',
        {'userNameOrEmailAddress': user, 'password': pass, 'rememberClient': true});
    token = res['accessToken'];
    final info = await _get('/api/services/app/Session/GetCurrentLoginInformations');
    final u = info['user'];
    userName = u?['userName'] ?? user;
    fullName = u == null ? user : '${u['name']} ${u['surname']}'.trim();
    final p = await SharedPreferences.getInstance();
    await p.setString('token', token!);
    await p.setString('userName', userName);
    await p.setString('fullName', fullName);
  }

  Future<void> register(String name, String surname, String email, String user, String pass) async {
    await _post('/api/services/app/Account/Register', {
      'name': name,
      'surname': surname,
      'emailAddress': email,
      'userName': user,
      'password': pass,
    });
  }

  // ---------------- đề thi
  Future<List<ExamItem>> getExams() async {
    final r = await _get('/api/services/app/StudentExam/GetExams') as List;
    return r.map((e) => ExamItem.fromJson(e as Map<String, dynamic>)).toList();
  }

  Future<AttemptPaper> startAttempt(int examId) async =>
      AttemptPaper.fromJson(await _post('/api/services/app/StudentExam/StartAttempt', {'examId': examId}));

  Future<AttemptPaper> getAttempt(int id) async =>
      AttemptPaper.fromJson(await _get('/api/services/app/StudentExam/GetAttempt', {'Id': '$id'}));

  Future<void> saveAnswers(int attemptId, Map<int, int?> answers) async {
    await _post('/api/services/app/StudentExam/SaveAnswers', {
      'attemptId': attemptId,
      'answers': answers.entries.map((e) => {'questionId': e.key, 'optionId': e.value}).toList(),
    });
  }

  Future<AttemptResult> submit(int attemptId, Map<int, int?> answers, {required bool auto}) async {
    final r = await _post('/api/services/app/StudentExam/Submit', {
      'attemptId': attemptId,
      'autoSubmit': auto,
      'answers': answers.entries.map((e) => {'questionId': e.key, 'optionId': e.value}).toList(),
    });
    return AttemptResult.fromJson(r);
  }

  Future<AttemptResult> getResult(int attemptId) async =>
      AttemptResult.fromJson(await _get('/api/services/app/StudentExam/GetResult', {'Id': '$attemptId'}));

  Future<List<HistoryItem>> getHistory() async {
    final r = await _get('/api/services/app/StudentExam/GetMyAttempts') as List;
    return r.map((e) => HistoryItem.fromJson(e as Map<String, dynamic>)).toList();
  }
}
