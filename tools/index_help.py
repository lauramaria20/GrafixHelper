import argparse
import hashlib
import json
from html.parser import HTMLParser
from pathlib import Path
import re

class Page(HTMLParser):
    def __init__(self):
        super().__init__(convert_charrefs=True)
        self.parts = []
        self.hidden = 0
        self.topic = None
        self.toc = []

    def handle_starttag(self, tag, attributes):
        attrs = dict(attributes)
        if tag in {'head', 'script', 'style'}:
            self.hidden += 1
        if tag in {'p', 'li', 'br', 'tr', 'h1', 'h2', 'h3', 'div'}:
            self.parts.append('\n')
        if tag == 'param':
            param = attrs.get('name', '').lower()
            if param == 'name':
                self.topic = attrs.get('value')
            if param == 'local':
                self.toc.append({'title': self.topic, 'member': attrs.get('value')})
                self.topic = None

    def handle_endtag(self, tag):
        if tag in {'head', 'script', 'style'}:
            self.hidden -= 1
        if tag in {'p', 'li', 'td', 'tr', 'h1', 'h2', 'h3', 'div'}:
            self.parts.append('\n')

    def handle_data(self, data):
        if not self.hidden:
            self.parts.append(re.sub(r'\s+', ' ', data))

    def paragraphs(self):
        return [x.strip() for x in ''.join(self.parts).splitlines() if x.strip()]


def parse(path):
    page = Page()
    payload = path.read_bytes()
    declared = re.search(rb'charset\s*=\s*([\w-]+)', payload, re.IGNORECASE)
    encoding = declared[1].decode('ascii') if declared else 'cp1252'
    try:
        decoded = payload.decode(encoding)
    except (LookupError, UnicodeDecodeError):
        encoding = 'cp1252'
        decoded = payload.decode(encoding, errors='replace')
    page.feed(decoded)
    return page, encoding


def sha256(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def main():
    parser = argparse.ArgumentParser(description='Index already extracted Grafix compiled HTML Help without opening the pages.')
    parser.add_argument('source', type=Path, help='Folder containing original CHM and history files')
    parser.add_argument('extracted', type=Path, help='Folder containing one extracted subfolder per CHM basename')
    parser.add_argument('--output', type=Path, help='Write evidence metadata JSON')
    parser.add_argument('--text', type=Path, help='Optional folder for topic text used during analysis')
    args = parser.parse_args()
    evidence = {'method': '7-Zip CHM extraction followed by Python HTMLParser', 'scope': ['CHM inventory and static topic text', 'History document SHA-256'], 'help': [], 'histories': []}
    for name in ('contix', 'gestix', 'Imobix', 'salix', 'ajutor'):
        archive = args.source / (name + '.chm')
        folder = args.extracted / name
        members = list(sorted((path for path in folder.rglob('*') if path.is_file()), key=lambda path: str(path).lower()))
        if not members:
            parser.error(f'No extracted members for {archive}')
        findings = {'path': str(archive), 'sha256': sha256(archive), 'extractedFileCount': len(members), 'topics': [], 'tableOfContents': []}
        for member in members:
            relative = member.relative_to(folder).as_posix()
            extension = member.suffix.lower()
            if extension == '.hhc':
                toc, _ = parse(member)
                findings['tableOfContents'].append({'member': relative, 'sha256': sha256(member), 'entries': toc.toc})
            if extension in {'.htm', '.html'}:
                page, encoding = parse(member)
                paragraphs = page.paragraphs()
                findings['topics'].append({'member': relative, 'sha256': sha256(member), 'encodingUsed': encoding, 'firstParagraph': paragraphs[0] if paragraphs else None})
                if args.text:
                    output = args.text / name / relative
                    output.parent.mkdir(parents=True, exist_ok=True)
                    output.with_suffix('.txt').write_text('\n'.join(paragraphs) + '\n', encoding='utf-8')
        evidence['help'].append(findings)
    for name in ('ContixIstoric.txt', 'ContixIstoric2015.txt', 'GestixIstoric.txt', 'ImobixIstoric.txt', 'SalixIstoric.txt', 'CITESTE-MA.TXT'):
        path = args.source / name
        evidence['histories'].append({'path': str(path), 'sha256': sha256(path)})
    serialized = json.dumps(evidence, indent=2, ensure_ascii=False) + '\n'
    if args.output:
        args.output.write_text(serialized, encoding='utf-8')
    else:
        print(serialized, end='')


if __name__ == '__main__':
    main()
