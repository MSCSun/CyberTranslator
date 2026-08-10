export interface SyncedLyricLine {
  time: number;
  text: string;
  section?: string;
}

const LRC_TIMESTAMP = /^\[(\d{1,2}):(\d{2})(?:[.:](\d{1,3}))?\]\s*(.*)$/;
const METADATA_TAG = /^\[(ti|ar|al|by|offset|length):/i;

/** 歌词是否含 LRC 时间戳行 */
export function hasLrcTimestamps(lyrics?: string): boolean {
  if (!lyrics?.trim()) return false;
  return lyrics.split('\n').some(line => LRC_TIMESTAMP.test(line.trim()));
}

function lrcFractionToSeconds(fraction?: string): number {
  if (!fraction) return 0;
  const digits = fraction.trim();
  if (!digits) return 0;
  // LRC 标准为 2 位百分秒；3 位为毫秒
  if (digits.length <= 2) {
    return Number.parseInt(digits.padEnd(2, '0'), 10) / 100;
  }
  return Number.parseInt(digits.padEnd(3, '0').slice(0, 3), 10) / 1000;
}

function lrcToSeconds(minutes: string, seconds: string, fraction?: string): number {
  const min = Number.parseInt(minutes, 10) || 0;
  const sec = Number.parseInt(seconds, 10) || 0;
  return min * 60 + sec + lrcFractionToSeconds(fraction);
}

function isSectionTag(label: string): boolean {
  if (/^\d{1,2}:\d{2}/.test(label)) return false;
  return /^(verse|chorus|bridge|intro|outro|pre-chorus|hook|refrain|interlude|段|主歌|副歌|桥段|前奏|间奏)/i.test(label)
    || /^verse\s*\d*$/i.test(label)
    || /^chorus\s*\d*$/i.test(label)
    || label.length <= 24;
}

function interpolateMissingTimes(lines: SyncedLyricLine[], duration: number): SyncedLyricLine[] {
  const result = lines.map(line => ({ ...line }));
  for (let i = 0; i < result.length; i++) {
    if (result[i].time >= 0) continue;

    let prev = i - 1;
    while (prev >= 0 && result[prev].time < 0) prev--;
    let next = i + 1;
    while (next < result.length && result[next].time < 0) next++;

    const prevTime = prev >= 0 ? result[prev].time : 0;
    const nextTime =
      next < result.length
        ? result[next].time
        : duration > prevTime
          ? duration - 0.5
          : prevTime + 3;
    const gap = Math.max(next - prev, 1);
    const step = (nextTime - prevTime) / gap;
    result[i].time = prevTime + step * (i - prev);
  }
  return result;
}

function estimateLineTimes(lines: Omit<SyncedLyricLine, 'time'>[], duration: number): SyncedLyricLine[] {
  if (lines.length === 0) return [];

  if (!duration || duration <= 0 || !Number.isFinite(duration)) {
    return lines.map((line, index) => ({ ...line, time: index * 2.5 }));
  }

  const intro = Math.min(8, Math.max(2, duration * 0.06));
  const outro = Math.min(5, Math.max(1, duration * 0.04));
  const span = Math.max(duration - intro - outro, lines.length * 1.2);
  const step = span / lines.length;

  return lines.map((line, index) => ({
    ...line,
    time: intro + index * step
  }));
}

/** 解析歌词为带时间轴的行，支持 LRC 与纯文本估算 */
export function parseLyricsForSync(lyrics: string, duration = 0): SyncedLyricLine[] {
  const text = lyrics?.trim();
  if (!text) return [];

  const rawLines = text.split('\n');
  const parsed: SyncedLyricLine[] = [];
  let currentSection: string | undefined;
  let hasExplicitTiming = false;

  for (const raw of rawLines) {
    const line = raw.trim();
    if (!line || METADATA_TAG.test(line)) continue;

    const lrcMatch = LRC_TIMESTAMP.exec(line);
    if (lrcMatch) {
      hasExplicitTiming = true;
      const lyricText = lrcMatch[4]?.trim();
      if (!lyricText) continue;
      parsed.push({
        time: lrcToSeconds(lrcMatch[1], lrcMatch[2], lrcMatch[3]),
        text: lyricText,
        section: currentSection
      });
      continue;
    }

    const bracketMatch = /^\[(.+)\]$/.exec(line);
    if (bracketMatch && isSectionTag(bracketMatch[1])) {
      currentSection = bracketMatch[1];
      continue;
    }

    parsed.push({ time: -1, text: line, section: currentSection });
  }

  const singable = parsed.filter(item => item.text.length > 0);
  if (singable.length === 0) return [];

  if (hasExplicitTiming) {
    const effectiveDuration =
      duration > 0 ? duration : Math.max(...singable.map(l => l.time).filter(t => t >= 0), 0) + 4;
    return interpolateMissingTimes(singable, effectiveDuration);
  }

  return estimateLineTimes(
    singable.map(({ text: lyricText, section }) => ({ text: lyricText, section })),
    duration
  );
}

/** 根据当前播放时间找到应高亮的行索引（以下一行开始时间为界） */
export function findActiveLyricIndex(lines: SyncedLyricLine[], currentTime: number): number {
  if (!lines.length || currentTime < 0) return -1;

  for (let i = lines.length - 1; i >= 0; i--) {
    if (currentTime + 0.02 >= lines[i].time) return i;
  }
  return -1;
}

export function lyricLineState(
  index: number,
  activeIndex: number
): 'past' | 'active' | 'upcoming' | 'idle' {
  if (activeIndex < 0) return 'idle';
  if (index < activeIndex) return 'past';
  if (index === activeIndex) return 'active';
  return 'upcoming';
}
