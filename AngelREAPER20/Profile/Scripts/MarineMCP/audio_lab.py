"""安格尔全曲计量器，供 angel_analysis.py 的独立工作进程调用。

信号源仅来自调用方已确认的本机文件。FFmpeg 对整段音频一次解码，
流式生成 100 ms 帧统计；Python 顺序归并，内存不随 PCM 时长增长。
所有摘要仅包含统计量。不得把带路径的外部程序诊断直接返回客户端。
自测见 test_audio.py，短片段回传仍使用原 sonic.py。
"""
import html
import json
import math
import os
import re
import shutil
import subprocess
import tempfile
import time
from pathlib import Path


# 全曲路径仅支持本地常见音频容器。拒绝含视频或播放列表的通用输入，
# 避免报告中的立体声判断被多声道默认下混误导。
EXTENSIONS = {'.wav', '.wave', '.flac', '.ogg', '.opus', '.aif', '.aiff', '.mp3', '.m4a', '.aac', '.wv', '.caf'}
BANDS = ['0–60', '60–140', '140–300', '300–800', '800–2000', '2000–5000', '5000–10000', '10000–24000']
HIDDEN = getattr(subprocess, 'CREATE_NO_WINDOW', 0)
SR = 48000
STEP = SR // 10


class AnalysisError(Exception):
    """可公开的错误代码。原始 stderr 和磁盘路径保留在本机。"""


def executable(name):
    """定位已安装的 FFmpeg。Codex 常在 WinGet 安装前启动，PATH 可能过期。"""
    found = shutil.which(name)
    if found:
        return found
    packages = Path.home() / 'AppData/Local/Microsoft/WinGet/Packages'
    for exe in sorted(packages.glob(f'Gyan.FFmpeg_*/ffmpeg-*/bin/{name}.exe'), reverse=True):
        if exe.is_file():
            return str(exe)
    raise AnalysisError('FFMPEG_UNAVAILABLE')


def local_audio(value):
    """再次检查绝对路径和文件类型。调用者负责核对授权的工程、档位或采样根。"""
    path = Path(value)
    if (not path.is_absolute() or str(path).startswith(('\\\\', '//'))
            or path.suffix.lower() not in EXTENSIONS):
        raise AnalysisError('LOCAL_AUDIO_REQUIRED')
    path = path.resolve()
    if not path.is_file() or str(path).startswith(('\\\\', '//')) or path.suffix.lower() not in EXTENSIONS:
        raise AnalysisError('AUDIO_OFFLINE')
    return path


def stamp(path):
    """在开始和完成各取一次，检测用户重新渲染覆盖同名文件的情况。"""
    st = path.stat()
    return [st.st_size, st.st_mtime_ns]


def probe(path):
    """返回容器标签之前的采样率、声道与近似长度。实际时长在解码时重新计数。"""
    cmd = [executable('ffprobe'), '-v', 'error', '-protocol_whitelist', 'file',
           '-select_streams', 'a:0', '-show_entries',
           'stream=sample_rate,channels,codec_name:format=duration', '-of', 'json', str(path)]
    try:
        result = subprocess.run(cmd, stdin=subprocess.DEVNULL, capture_output=True,
                                timeout=15, check=True, creationflags=HIDDEN)
        raw = json.loads(result.stdout)
        st = raw['streams'][0]
        channels = int(st['channels'])
        if channels not in (1, 2):
            raise AnalysisError('MONO_OR_STEREO_REQUIRED')
        length = float(raw.get('format', {}).get('duration', 0))
        return dict(channels=channels, sample_rate=int(st['sample_rate']),
                    codec=st['codec_name'], duration_s=length if math.isfinite(length) else 0)
    except (KeyError, ValueError, IndexError, subprocess.SubprocessError):
        raise AnalysisError('AUDIO_PROBE_FAILED') from None


def _filters():
    """固定图。K 加权及门限由 ebur128 实现，旁路统计均使用浮点数据。

    左右声道和中声道的 RMS 可重建互相关，省去全量 PCM 传输。
    八带分频仅为听感比较，Linkwitz-Riley 的分频重叠会影响百分比。
    保留原采样率的响度分支避免高采样率文件先被低通再测峰值。
    """
    bands = ''.join('[b%d]' % i for i in range(8))
    graph = [
        '[0:a:0]asetpts=N/SR/TB,asplit=2[meter][wave]',
        '[meter]ebur128=peak=true+sample:metadata=1:framelog=verbose,'
        'ametadata=mode=print:file=lu.log,anullsink',
        f'[wave]aresample={SR},aformat=sample_fmts=fltp:channel_layouts=stereo,'
        f'asetnsamples=n={STEP}:p=0,asplit=3[lr][mix][bands]',
        '[lr]astats=metadata=1:reset=1:measure_perchannel=RMS_level+DC_offset+Peak_level:'
        'measure_overall=Number_of_samples,ametadata=mode=print:file=lr.log[out]',
        '[mix]pan=mono|c0=0.5*c0+0.5*c1,astats=metadata=1:reset=1:measure_perchannel=none:'
        'measure_overall=RMS_level,ametadata=mode=print:file=mid.log,anullsink',
        '[bands]acrossover=split=60 140 300 800 2000 5000 10000:order=4th:precision=float'+bands
    ]
    for i in range(8):
        graph.append(f'[b{i}]astats=metadata=1:reset=1:measure_perchannel=none:'
                     f'measure_overall=RMS_level,ametadata=mode=print:file=b{i}.log,anullsink')
    return ';'.join(graph)


def _stream(path, scratch, duration, pulse):
    """每 250 ms 轮询任务取消标志。只终止当前任务创建的子进程。"""
    cmd = [executable('ffmpeg'), '-hide_banner', '-nostdin', '-nostats', '-loglevel', 'info',
           '-protocol_whitelist', 'file', '-xerror', '-i', str(path),
           '-filter_complex_threads', '1', '-filter_complex', _filters(),
           '-map', '[out]', '-f', 'null', '-']
    with (scratch/'diagnostic').open('wb') as log:
        proc = subprocess.Popen(cmd, cwd=scratch, stdout=subprocess.DEVNULL, stdin=subprocess.DEVNULL,
                                stderr=log, creationflags=HIDDEN)
        try:
            while proc.poll() is None:
                # 用帧统计日志长度近似显示进度，不把进度估值当作实际测量时长。
                st = scratch/'lr.log'
                size = st.stat().st_size if st.is_file() else 0
                pulse(min(.9, .9*size/max(1, duration*3150)))
                time.sleep(.2)
            if proc.returncode:
                raise AnalysisError('DECODE_FAILED')
        finally:
            if proc.poll() is None:
                proc.kill()
                proc.wait()
    # 元数据中的峰值为线性幅度，仅三位小数。对极低电平和尾部残帧优先参考最终 dB 摘要。
    with (scratch/'diagnostic').open('rb') as log:
        log.seek(max(0, log.seek(0, 2)-16384))
        matches = re.findall(rb'True peak:\s+Peak:\s*([-\d.]+)\s*dBFS', log.read())
        return float(matches[-1]) if matches else None


def _frames(path):
    """读取 FFmpeg 单个统计分支。缺失键应由调用方判定，不能用上帧数据补齐。"""
    with path.open('r', encoding='ascii', errors='ignore') as f:
        data = {}
        for line in f:
            if line.startswith('frame:'):
                if data:
                    yield data
                data = {}
            elif '=' in line:
                key, value = line.split('=', 1)
                if key.startswith(('lavfi.astats.', 'lavfi.r128.')):
                    try:
                        data[key.split('.', 2)[2]] = float(value)
                    except ValueError:
                        pass
        if data:
            yield data


def _power(db):
    """负无穷代表静音；非数值音频不能成为有效的母带报告。"""
    if db == -math.inf:
        return 0.
    if not math.isfinite(db):
        raise AnalysisError('INVALID_SIGNAL')
    return 10**(db/10)


def _db(value):
    return round(10*math.log10(value), 2) if value > 0 else None


def _phase(left, right, mid):
    """利用 E[(L+R)²/4] 计算归一化互相关。单边静音时相关性未定义。"""
    if min(left, right) < 1e-18:
        return None
    value = (4*mid-left-right)/(2*math.sqrt(left*right))
    return round(max(-1., min(1., value)), 4)


def _combine(work, info, true_peak, pulse):
    """按样本数量加权，处理末尾不足 100 ms 的音频。曲线原始点按 1 秒汇总。"""
    mid = _frames(work/'mid.log')
    bands = [_frames(work/f'b{i}.log') for i in range(8)]
    lu = _frames(work/'lu.log')
    sources = [mid, *bands, lu]
    powers = [0.] * 8
    left = right = mono = dc_l = dc_r = pk = 0.
    n = 0
    result = {}
    bucket = []
    trend = []
    short_loudness = []
    anti_seconds = 0.
    # 每个点的瞬时响度是该秒内 400 ms 窗的最大值，而非该秒的积分响度。
    moment = None
    short = None
    true_amp = 0.
    try:
        for j, row in enumerate(_frames(work/'lr.log')):
            if j % 500 == 0:
                pulse(.91+.07*min(1, j/max(1, 10*info['duration_s'])))
            count = int(row['Overall.Number_of_samples'])
            l = _power(row['1.RMS_level'])
            r = _power(row['2.RMS_level'])
            m = _power(next(mid)['Overall.RMS_level'])
            p = _power(max(row['1.Peak_level'], row['2.Peak_level']))
            pk = max(pk, p)
            left += l*count
            right += r*count
            mono += m*count
            dc_l += row['1.DC_offset']*count
            dc_r += row['2.DC_offset']*count
            for k, stream in enumerate(bands):
                powers[k] += _power(next(stream)['Overall.RMS_level'])*count
            n += count
            # 输入采样率与 48 kHz 分支的最后几帧可能因重采样取整相差 1 帧。
            stats = next(lu, None)
            if stats:
                result = stats
                true_amp = max(true_amp, stats.get('true_peak', 0.))
                if j >= 3 and stats.get('M', -120) > -120:
                    moment = max(moment if moment is not None else -120, stats['M'])
                short = stats['S'] if j >= 29 and stats.get('S', -120) > -120 else None
            if short is not None and j%10 == 9 and short>-70:
                short_loudness.append(short)
            bucket.append((count, l, r, m, p))
            if j % 10 == 9 or count < STEP:
                trend.append(_point(bucket, n, moment, short, info['channels']))
                bucket, moment = [], None
            if (_phase(l, r, m) or 0) < -.3 and l+r > 1e-7:
                anti_seconds += count/SR
        if bucket:
            trend.append(_point(bucket, n, moment, short, info['channels']))
        for final in lu:
            result = final
            true_amp = max(true_amp, final.get('true_peak', 0.))
    except (KeyError, StopIteration):
        raise AnalysisError('INCOMPLETE_METER_DATA') from None
    finally:
        for source in sources:
            source.close()
    if not n:
        raise AnalysisError('NO_AUDIO')
    # FFmpeg 对单声道转立体声默认衰减每侧 3 dB。恢复文件原有电平后再报告。
    scale = 2 if info['channels']==1 else 1
    signal = (left+right)/2
    pkdb = _db(pk*scale)
    tp = _db(true_amp*true_amp) if true_amp >= .05 else true_peak
    tp = max([x for x in (tp, pkdb) if x is not None], default=None)
    total = sum(powers)
    integrated = result.get('I', -70)
    integrated = round(integrated, 2) if n >= .4*SR and integrated > -70 else None
    # 新启动 3 秒内 S 值尚未填满，部分 FFmpeg 版本此时报告固定 20 LU。
    # 按 1 秒步进对完整的 3 秒窗应用 −70 LUFS 绝对门限和相对 −20 LU 门限，
    # 取有效分布 10% 到 95% 范围。只有一个有效窗时不声称动态范围为零。
    lra = None
    if len(short_loudness)>1 and integrated is not None:
        avg = sum(_power(v) for v in short_loudness)/len(short_loudness)
        valid = sorted(v for v in short_loudness if _power(v)>=avg*.01)
        if len(valid)>1:
            lra = round(valid[round(.95*(len(valid)-1))]-valid[round(.1*(len(valid)-1))], 2)
    if integrated is not None and not math.isfinite(integrated):
        raise AnalysisError('INVALID_SIGNAL')
    # 缓存上限按点数而非 PCM 限制。短节目每秒一个点，长节目等时分组，保留峰值。
    return dict(duration_s=round(n/SR, 3), integrated_lufs=integrated, lra_lu=lra,
                true_peak_dbtp=tp, sample_peak_dbfs=pkdb, rms_dbfs=_db(signal/n*scale),
                correlation=_phase(left, right, mono) if info['channels']==2 else None,
                mono_loss_db=_db(mono/signal) if signal else None,
                mono_null=bool(signal and mono<signal*1e-10), anti_phase_s=round(anti_seconds, 2),
                dc_offset=[round(v/n*math.sqrt(scale), 6) for v in (dc_l, dc_r)][:info['channels']],
                bands_pct={band:round(100*v/total,2) if total else 0. for band,v in zip(BANDS,powers)},
                timeline=_compact(trend, 900))


def _point(samples, n, moment, short, channels):
    """秒级动态曲线使用已归并的真实样本数，保留最后不足一秒的数据。"""
    l,r,m = (sum(row[k]*row[0] for row in samples) for k in (1,2,3))
    return dict(end_s=round(n/SR, 3), momentary_max=moment, short_term=short,
                peak_dbfs=_db(max(row[4] for row in samples)*(2 if channels==1 else 1)),
                correlation=_phase(l,r,m) if channels==2 else None)


def _compact(points, limit):
    """长曲线只在显示时降采样，最差相位和最高峰值不会被平均抹去。"""
    size = max(1, math.ceil(len(points)/limit))
    out = []
    for i in range(0,len(points),size):
        part = points[i:i+size]
        row = dict(part[-1])
        for k in ('momentary_max','peak_dbfs','correlation'):
            values = [p[k] for p in part if p[k] is not None]
            row[k] = (min(values) if k=='correlation' else max(values)) if values else None
        out.append(row)
    return out


def measure(path, workdir, pulse=lambda x:None):
    """完整分析一个已授权文件。pulse(0..1) 接收进度，可抛出异常取消。"""
    path = local_audio(path)
    before = stamp(path)
    info = probe(path)
    with tempfile.TemporaryDirectory(dir=workdir) as temp:
        scratch = Path(temp)
        peak = _stream(path, scratch, info['duration_s'], pulse)
        info.update(_combine(scratch, info, peak, pulse))
    if before != stamp(path):
        raise AnalysisError('AUDIO_CHANGED')
    info['name'] = path.name
    info['warnings'] = checklist(info)
    pulse(1.)
    return info


def checklist(info):
    """这些阈值只是复听提示。目标响度、动态范围和导出格式由制作方决定。"""
    flags = []
    if info['integrated_lufs'] is None:
        flags.append('片段不足 400 ms 或信号低于响度门限')
    if info['lra_lu'] is None:
        flags.append('完整的 3 秒短时响度窗不足两个')
    if (info['true_peak_dbtp'] or 0) >= -1 and info['true_peak_dbtp'] is not None:
        flags.append('估算真峰值达到 −1 dBTP，建议核对编码余量')
    if info['mono_null'] or (info['mono_loss_db'] or 0) < -6:
        flags.append('折叠为单声道时电平明显下降')
    if info['anti_phase_s'] >= .3:
        flags.append('存在负相关片段，建议检查宽度和极性')
    if max(map(abs,info['dc_offset'])) > .01:
        flags.append('直流分量偏大')
    return flags


def compare(a,b):
    """以 A 为目标、B 为参考。建议调整 B 的监听增益，不写入轨道或文件。"""
    delta = {k:round(b[k]-a[k],2) for k in ('integrated_lufs','true_peak_dbtp','lra_lu','rms_dbfs','correlation')
             if a.get(k) is not None and b.get(k) is not None}
    norm = -delta['integrated_lufs'] if 'integrated_lufs' in delta else None
    peak = b.get('true_peak_dbtp')
    changes = {k:round(b['bands_pct'][k]-a['bands_pct'][k],2) for k in BANDS}
    return dict(delta_b_minus_a=delta, match_b_gain_db=norm,
                matched_b_peak_dbtp=round(peak+norm,2) if norm is not None and peak is not None else None,
                bands_delta_percentage_points=changes,
                spectral_overlap_pct=round(sum(min(a['bands_pct'][k],b['bands_pct'][k]) for k in BANDS),2),
                check_bands=[k for k in BANDS if min(a['bands_pct'][k],b['bands_pct'][k]) >= 8])


def _value(value, unit=''):
    """统一报告缺失值格式；没有数据时不能显示零。"""
    return '—' if value is None else f'{value:g} {unit}'


def _plot(points):
    """按真实秒数投影。断开的窗口不画连线，避免制造不存在的静音或峰值。"""
    width=900
    end=max(.001,points[-1]['end_s'])
    svg=['<svg viewBox="0 0 1000 220" role="img" aria-label="按时长绘制的响度和峰值曲线">']
    for level in (0,-12,-24,-36,-48):
        y=20-level*3.5
        svg.append(f'<path d="M60 {y}h900" stroke="var(--rule)"/><text x="12" y="{y+5}">{level}</text>')
    for p in range(5):
        sec=int(end*p/4)
        svg.append(f'<text x="{60+width*p/4}" y="212" text-anchor="middle">{sec//60}:{sec%60:02d}</text>')
    for key,col in [('peak_dbfs','var(--muted)'),('momentary_max','var(--red)'),('short_term','var(--gold)')]:
        pen='M'
        path=[]
        for row in points:
            if row.get(key) is None:
                pen='M'
                continue
            x=60+width*row['end_s']/end
            y=20-3.5*max(-48,min(5,row[key]))
            path.append(f'{pen}{x:.1f},{y:.1f}')
            if pen=='M':
                path.append('h.1')
            pen='L'
        if path:
            svg.append(f'<path fill="none" stroke="{col}" stroke-width="2.2" stroke-linecap="round" d="{"".join(path)}"/>')
    return ''.join(svg)+'</svg>'


def report_html(report):
    """生成无脚本、无外部依赖、可打印的日夜自适应报告，所有文件名按纯文本转义。"""
    page=['''<!doctype html><html lang="zh-CN"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>安格尔 · 全曲分析</title><style>
:root{color-scheme:light dark;--bg:#faf4f1;--fg:#3b2c32;--card:#fffefd;--rule:#e7d6d2;--gold:#815216;--red:#b21e40;--muted:#765f65}
@media(prefers-color-scheme:dark){:root{--bg:#2e262f;--fg:#fff2eb;--card:#3c303c;--rule:#624954;--gold:#f3ce8d;--red:#ff99a6;--muted:#debfbe}}
body{margin:auto;max-width:980px;padding:clamp(14px,3vw,44px);font:1rem/1.65 "Segoe UI","Microsoft YaHei",sans-serif;background:var(--bg);color:var(--fg);overflow-wrap:anywhere}
h1,h2,h3,p{margin:.45em 0}header{color:var(--gold);letter-spacing:.15em;font-size:.85rem}section{margin:1.5rem 0;padding:clamp(.8rem,2vw,1.6rem);background:var(--card);border-top:3px solid var(--red)}
b,h3{color:var(--red)}em{font-style:normal;color:var(--gold)}p,small{color:var(--muted)}dl{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(12rem,100%),1fr));gap:1rem}
dt{color:var(--muted);font-size:.92rem}dd{margin:0;font-weight:600;font-size:1.18rem;font-variant-numeric:tabular-nums}
svg{width:100%;height:auto}svg text{font-size:15px;fill:var(--fg)}.band{display:grid;grid-template-columns:minmax(6rem,9rem) 1fr 5rem;gap:.5rem;align-items:center;font-size:.93rem}
.band span:last-child{text-align:right;font-variant-numeric:tabular-nums}.band div{height:.6rem;background:var(--rule)}.band i{background:var(--gold);display:block;height:100%}
@media print{body{--bg:white;--card:white;--fg:black;--muted:#444;--red:#8b0c28;--gold:#624209;--rule:#ddd}section{break-inside:avoid}}
</style><header>ANGEL　/　SPIDER LILY STAGE</header><h1>全曲分析</h1>''']
    page.append(f'<small>{html.escape(report["created_utc"])}　·　本机测量</small>')
    if 'comparison' in report:
        d=report['comparison']
        page.append('<section><h2>参考对比</h2><dl>')
        for label,val,unit in [('B 相对 A',d['delta_b_minus_a'].get('integrated_lufs'),'LU'),
                               ('B 的建议监听增益',d['match_b_gain_db'],'dB'),
                               ('匹配后 B 的峰值估计',d['matched_b_peak_dbtp'],'dBTP'),
                               ('八段能量重叠',d['spectral_overlap_pct'],'%')]:
            page.append(f'<div><dt>{label}</dt><dd>{_value(val,unit)}</dd></div>')
        page.append('</dl><p>建议优先对照试听的共同频段　'+('、'.join(d['check_bands'])+' Hz' if d['check_bands'] else '—')+
                    '。频带重叠仅提供线索。监听增益没有写入音频或轨道。</p></section>')
    for slot in ('a','b'):
        if slot not in report:
            continue
        d=report[slot]
        page.append(f'<section><h2><b>{slot.upper()}</b>　{html.escape(d["name"])}</h2>'
                    f'<p>{html.escape(d["codec"])}　·　{d["sample_rate"]} Hz　·　{d["channels"]} 声道　·　{d["duration_s"]} 秒</p><dl>')
        for label,k,unit in [('积分响度','integrated_lufs','LUFS'),('响度范围','lra_lu','LU'),
                             ('估算真峰值','true_peak_dbtp','dBTP'),('均方根电平','rms_dbfs','dBFS'),
                             ('左右相关性','correlation',''),('单声道电平变化','mono_loss_db','dB'),
                             ('明显负相关时长','anti_phase_s','s'),('采样峰值','sample_peak_dbfs','dBFS')]:
            val='完全抵消' if k=='mono_loss_db' and d['mono_null'] else _value(d[k],unit)
            page.append(f'<div><dt>{label}</dt><dd>{val}</dd></div>')
        page.append('</dl><h3>导出复核</h3>')
        for warning in d['warnings'] or ['当前规则未触发警告，交付前仍需检查目标格式和试听。']:
            page.append(f'<p>{html.escape(warning)}</p>')
        page.append('<h3>动态走势</h3><p><b>400 ms 窗峰值响度</b>　<em>3 秒短时响度</em>　采样峰值</p>')
        page.append(_plot(d['timeline']))
        page.append('<h3>频段能量估算</h3>')
        for band,level in d['bands_pct'].items():
            page.append(f'<div class="band"><span>{band} Hz</span><div><i style="width:{level:.2f}%"></i></div><span>{level:.2f}%</span></div>')
        page.append('</section>')
    page.append('<p>响度取自 FFmpeg EBU R128，响度范围按完整 3 秒窗门限估算。相位与分频使用 48 kHz 分析流。单声道按左右平均估算。图形按时长聚合，低于 −48 的读数贴底显示。计量结果用于制作复核。</p></html>')
    return ''.join(page)
