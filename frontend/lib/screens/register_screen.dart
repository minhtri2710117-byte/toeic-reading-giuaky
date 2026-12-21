import 'package:material_ui/material_ui.dart';
import '../services/api.dart';
import '../theme.dart';

class RegisterScreen extends StatefulWidget {
  const RegisterScreen({super.key});
  @override
  State<RegisterScreen> createState() => _RegisterScreenState();
}

class _RegisterScreenState extends State<RegisterScreen> {
  final _name = TextEditingController();
  final _surname = TextEditingController();
  final _email = TextEditingController();
  final _user = TextEditingController();
  final _pass = TextEditingController();
  bool _busy = false;
  String? _error;

  Future<void> _register() async {
    if ([_name, _surname, _email, _user, _pass].any((c) => c.text.trim().isEmpty)) {
      setState(() => _error = 'Vui lòng nhập đầy đủ thông tin.');
      return;
    }
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      await Api.instance.register(_name.text.trim(), _surname.text.trim(), _email.text.trim(), _user.text.trim(), _pass.text);
      if (!mounted) return;
      ScaffoldMessenger.of(context).showSnackBar(const SnackBar(content: Text('Đăng ký thành công! Hãy đăng nhập.')));
      Navigator.of(context).pop();
    } on ApiException catch (e) {
      setState(() => _error = e.message);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  Widget _field(TextEditingController c, String label, IconData icon, {bool pass = false, TextInputType? type}) => Padding(
        padding: const EdgeInsets.only(bottom: 12),
        child: TextField(
          controller: c,
          obscureText: pass,
          keyboardType: type,
          decoration: InputDecoration(labelText: label, prefixIcon: Icon(icon)),
        ),
      );

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(title: const Text('Đăng ký tài khoản', style: TextStyle(fontWeight: FontWeight.w700))),
      body: ListView(padding: const EdgeInsets.all(20), children: [
        Row(children: [
          Expanded(child: _field(_surname, 'Họ', Icons.badge_outlined)),
          const SizedBox(width: 10),
          Expanded(child: _field(_name, 'Tên', Icons.badge_outlined)),
        ]),
        _field(_email, 'Email', Icons.email_outlined, type: TextInputType.emailAddress),
        _field(_user, 'Tên đăng nhập', Icons.person_outline),
        _field(_pass, 'Mật khẩu', Icons.lock_outline, pass: true),
        const Text('Mật khẩu tối thiểu 6 ký tự, gồm chữ hoa, chữ thường và số.', style: TextStyle(color: AppColors.muted, fontSize: 12)),
        if (_error != null) Padding(padding: const EdgeInsets.only(top: 10), child: Text(_error!, style: const TextStyle(color: AppColors.bad))),
        const SizedBox(height: 18),
        FilledButton(
          onPressed: _busy ? null : _register,
          child: _busy ? const SizedBox(width: 22, height: 22, child: CircularProgressIndicator(strokeWidth: 2.5, color: Colors.white)) : const Text('Đăng ký'),
        ),
      ]),
    );
  }
}
