# LightTranslate • MIT. Offline helper. No network or per-user Python installation.
import base64, importlib.util, json, os, re, sys, time
from pathlib import Path

HOME = Path(sys.executable).parent
def emit(*parts):
    print(json.dumps(parts, ensure_ascii=True, separators=(',', ':')), flush=True)

def init():
    global dll, ct, spm
    lib = HOME / 'ctranslate2'
    dll = os.add_dll_directory(str(lib))
    spec = importlib.util.spec_from_file_location('_ext', next(lib.glob('_ext*.pyd')))
    ct = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(ct)
    import sentencepiece as spm

class Direction:
    def __init__(self, name):
        path = HOME / name
        meta = json.loads((path / 'metadata.json').read_text(encoding='utf-8-sig'))
        if (meta.get('from_code') + '_' + meta.get('to_code')) != name:
            raise ValueError('direction')
        self.prefix = meta.get('target_prefix') or ''
        self.sp = spm.SentencePieceProcessor(model_proto=(path / 'sentencepiece.model').read_bytes())
        self.translator = ct.Translator(str(path / 'model'), device='cpu',
            compute_type='int8' if 'int8' in ct.get_supported_compute_types('cpu') else 'default',
            inter_threads=1, intra_threads=min(4, max(1, (os.cpu_count() or 2)//2)))
        self.en = name == 'zh_en'

    def split(self, text):
        # Prefer sentence boundaries, preserve hard line breaks, never silently crop a long request.
        toks = self.sp.encode(text, out_type=str)
        if len(toks) <= 180:
            if toks:
                yield toks
            return
        mid = len(text)//2
        pts = [m.end() for m in re.finditer(r'[。？！；，、,;!?]|\s+', text) if mid//2 < m.end() < mid*1.5]
        cut = min(pts, key=lambda x:abs(mid-x)) if pts else mid
        if not 0 < cut < len(text):
            raise ValueError('chunk')
        yield from self.split(text[:cut])
        yield from self.split(text[cut:])

    def translate(self, text):
        pieces = re.split(r'(\r\n|\r|\n)', text)
        batch, loc = [], {}
        for i, line in enumerate(pieces):
            if not re.search('[a-zA-Z\u3400-\u9fff]', line):
                continue
            start = len(batch)
            batch.extend(self.split(line.strip()))
            if start == len(batch):
                raise ValueError('empty')
            loc[i] = (start,len(batch))
        if not batch:
            return text
        options = {'target_prefix': [[self.prefix] for _ in batch]} if self.prefix else {}
        results = self.translator.translate_batch(batch,beam_size=2,max_batch_size=8,
            max_input_length=0,max_decoding_length=512,replace_unknowns=True,**options)
        outputs = []
        for result in results:
            tok = result.hypotheses[0]
            if len(tok)>=512:
                raise ValueError('truncation')
            if self.prefix and tok and tok[0]==self.prefix:
                tok = tok[1:]
            out = ''.join(tok).replace('\u2581',' ').strip()
            if not out or '<unk>' in out:
                raise ValueError('unknown')
            outputs.append(out)
        for i,(a,b) in loc.items():
            line = pieces[i]
            left = line[:len(line)-len(line.lstrip())]
            right = line[len(line.rstrip()):]
            pieces[i] = left + (' ' if self.en else '').join(outputs[a:b]) + right
        return ''.join(pieces)

def serve():
    phase = 'runtime'
    try:
        init()
        phase = 'zh_en'
        a = Direction(phase)
        phase = 'en_zh'
        b = Direction(phase)
        phase = 'test'
        start = time.perf_counter()
        en = a.translate('你好，明天可以发货吗？')
        mid = time.perf_counter()
        zh = b.translate(en)
        end = time.perf_counter()
        if not re.search('[a-zA-Z]{2}',en) or not re.search('[\u3400-\u9fff]',zh):
            raise ValueError('self-test')
        emit('ready', en, zh, round((mid-start)*1000), round((end-mid)*1000))
    except Exception as e:
        emit('error',phase,type(e).__name__)
        return
    for msg in sys.stdin.buffer:
        try:
            direction, raw = msg.strip().split(b' ',1)
            text = base64.b64decode(raw, validate=True).decode('utf8')
            if len(text)>12000 or direction not in (b'E',b'C'):
                raise ValueError('input')
            reply = (a if direction==b'E' else b).translate(text)
            emit('result',reply)
        except Exception as e:
            emit('failed',type(e).__name__)
if __name__=='__main__':
    serve()

