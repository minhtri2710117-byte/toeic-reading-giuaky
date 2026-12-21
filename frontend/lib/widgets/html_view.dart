import 'package:html/dom.dart' as dom;
import 'package:html/parser.dart' as html_parser;
import 'package:material_ui/material_ui.dart';
import '../services/api.dart';
import '../theme.dart';

/// Hiển thị bài đọc (HTML đơn giản do backend sinh ra: p, strong, em, br, table, ul/li, img, span.blank).
class HtmlView extends StatelessWidget {
  final String html;
  const HtmlView(this.html, {super.key});

  static const _base = TextStyle(fontSize: 15, height: 1.45, color: AppColors.text);

  @override
  Widget build(BuildContext context) {
    final frag = html_parser.parseFragment(html);
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: _blocks(frag.nodes),
    );
  }

  List<Widget> _blocks(List<dom.Node> nodes) {
    final out = <Widget>[];
    final inline = <dom.Node>[];
    void flush() {
      if (inline.isEmpty) return;
      final spans = _spans(inline, _base);
      if (spans.isNotEmpty) {
        out.add(Padding(
          padding: const EdgeInsets.only(bottom: 8),
          child: Text.rich(TextSpan(children: spans, style: _base)),
        ));
      }
      inline.clear();
    }

    for (final n in nodes) {
      if (n is dom.Element) {
        switch (n.localName) {
          case 'p':
            flush();
            final spans = _spans(n.nodes, _base);
            if (spans.isNotEmpty) {
              out.add(Padding(
                padding: const EdgeInsets.only(bottom: 8),
                child: Text.rich(TextSpan(children: spans, style: _base)),
              ));
            }
            continue;
          case 'table':
            flush();
            out.add(_table(n));
            continue;
          case 'ul':
            flush();
            for (final li in n.children.where((c) => c.localName == 'li')) {
              out.add(Padding(
                padding: const EdgeInsets.only(left: 6, bottom: 6),
                child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  const Text('•  ', style: _base),
                  Expanded(child: Text.rich(TextSpan(children: _spans(li.nodes, _base), style: _base))),
                ]),
              ));
            }
            continue;
          case 'img':
            flush();
            out.add(_image(n));
            continue;
        }
      }
      inline.add(n);
    }
    flush();
    return out;
  }

  Widget _image(dom.Element e) {
    var src = e.attributes['src'] ?? '';
    if (src.startsWith('/')) src = Api.instance.baseUrl + src;
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 6),
      child: ClipRRect(
        borderRadius: BorderRadius.circular(8),
        child: Image.network(src, errorBuilder: (_, __, ___) => const Text('[Không tải được hình ảnh]')),
      ),
    );
  }

  Widget _table(dom.Element t) {
    final rows = t.querySelectorAll('tr');
    final cols = rows.fold<int>(0, (m, r) => r.children.length > m ? r.children.length : m);
    if (cols == 0) return const SizedBox.shrink();
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 6),
      child: Table(
        border: TableBorder.all(color: const Color(0xFFCBD5E1), width: 1),
        defaultVerticalAlignment: TableCellVerticalAlignment.top,
        columnWidths: {
          for (var i = 0; i < cols; i++) i: const FlexColumnWidth(),
        },
        children: [
          for (final r in rows)
            TableRow(
              decoration: r.children.isNotEmpty && r.children.every((c) => c.localName == 'th')
                  ? const BoxDecoration(color: Color(0xFFEAF0FB))
                  : null,
              children: [
                for (var i = 0; i < cols; i++)
                  Padding(
                    padding: const EdgeInsets.all(6),
                    child: i < r.children.length
                        ? Text.rich(TextSpan(
                            children: _spans(
                                r.children[i].nodes,
                                r.children[i].localName == 'th'
                                    ? _base.copyWith(fontWeight: FontWeight.w700, fontSize: 13.5)
                                    : _base.copyWith(fontSize: 13.5)),
                          ))
                        : const SizedBox.shrink(),
                  ),
              ],
            ),
        ],
      ),
    );
  }

  List<InlineSpan> _spans(List<dom.Node> nodes, TextStyle style) {
    final out = <InlineSpan>[];
    for (final n in nodes) {
      if (n is dom.Text) {
        if (n.text.isNotEmpty) out.add(TextSpan(text: n.text, style: style));
      } else if (n is dom.Element) {
        switch (n.localName) {
          case 'strong':
          case 'b':
            out.addAll(_spans(n.nodes, style.copyWith(fontWeight: FontWeight.w700)));
          case 'em':
          case 'i':
            out.addAll(_spans(n.nodes, style.copyWith(fontStyle: FontStyle.italic)));
          case 'br':
            out.add(const TextSpan(text: '\n'));
          case 'span':
            if (n.classes.contains('blank')) {
              out.add(TextSpan(
                text: ' ${n.text.isEmpty ? '______' : n.text} ',
                style: style.copyWith(
                  fontWeight: FontWeight.w800,
                  color: AppColors.primaryDark,
                  backgroundColor: const Color(0xFFDBEAFE),
                ),
              ));
            } else {
              out.addAll(_spans(n.nodes, style));
            }
          case 'img':
            out.add(WidgetSpan(child: _image(n)));
          default:
            out.addAll(_spans(n.nodes, style));
        }
      }
    }
    return out;
  }
}
