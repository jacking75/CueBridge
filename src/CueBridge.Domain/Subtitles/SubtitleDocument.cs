using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using CueBridge.Domain.Common;

namespace CueBridge.Domain.Subtitles;
public sealed record SubtitleCue(string Id, long StartMs, long EndMs, string SourceText, string? TranslatedText = null,
    bool UserEdited = false, long? OriginalStartMs = null, long? OriginalEndMs = null, bool TranslationStale = false);
public sealed record SubtitleDocument(Guid Id, string Language, IReadOnlyList<SubtitleCue> Cues, int Revision = 1)
{
    public SubtitleDocument Edit(string id, string source, string? translation, int expectedRevision)
    {
        if (Revision != expectedRevision) throw Errors.Selection("오래된 문서 편집이다. 다시 열어야 한다.");
        return this with { Revision = Revision + 1, Cues = Cues.Select(c => c.Id != id ? c : c with { SourceText = source, TranslatedText = translation, UserEdited = true, TranslationStale = c.SourceText != source && translation == c.TranslatedText }).ToArray() };
    }
    public SubtitleDocument Offset(long offset, long? duration)
    {
        var cues = Cues.Select(c => c with { StartMs = checked(c.StartMs + offset), EndMs = checked(c.EndMs + offset) }).ToArray();
        if (cues.Any(c => c.StartMs < 0 || duration.HasValue && c.EndMs > duration.Value + 100)) throw Errors.Selection("오프셋 적용 시 음수 또는 영상 길이 초과가 발생한다.");
        return this with { Revision = Revision + 1, Cues = cues };
    }
}
public enum Severity { Info, Warning, Error, NotRun }
public sealed record ValidationIssue(string Rule, Severity Severity, string? CueId, string Message);
public sealed record ValidationReport(int Revision, IReadOnlyList<ValidationIssue> Issues)
{
    public bool HasErrors => Issues.Any(i => i.Severity == Severity.Error);
    public string Summary => $"오류 {Issues.Count(i => i.Severity == Severity.Error)} · 경고 {Issues.Count(i => i.Severity == Severity.Warning)} · 실제 청취 동기/의미: 미실행";
}
public static partial class SubtitleParser
{
    public static readonly UTF8Encoding StrictUtf8 = new(false, true);
    public static string Decode(byte[] bytes){try{return StrictUtf8.GetString(bytes);}catch(DecoderFallbackException){throw new AppException("SUB-ENC-001","UTF-8 자막 인코딩이 손상되었다.");}}
    [GeneratedRegex(@"^(?<start>\d{2,}:\d{2}:\d{2}[,.]\d{3}|\d{2}:\d{2}\.\d{3})\s+-->\s+(?<end>\d{2,}:\d{2}:\d{2}[,.]\d{3}|\d{2}:\d{2}\.\d{3})(?:\s+.*)?$")] private static partial Regex TimeLine();
    public static SubtitleDocument Parse(string text, string language = "und", bool? webVtt = null)
    {
        text = text.TrimStart('\uFEFF').Replace("\r\n", "\n").Replace('\r', '\n');
        bool vtt = webVtt ?? text.StartsWith("WEBVTT", StringComparison.Ordinal);
        if (vtt && !text.StartsWith("WEBVTT", StringComparison.Ordinal)) throw new AppException("SUB-SYN-001", "WebVTT 헤더가 없다.");
        var cues = new List<SubtitleCue>();
        foreach (var block in Regex.Split(text.Trim(), @"\n[ \t]*\n"))
        {
            var lines = block.Split('\n');
            if (vtt && (lines[0].StartsWith("WEBVTT", StringComparison.Ordinal) || Regex.IsMatch(lines[0], "^(NOTE|STYLE|REGION)( |$)"))) continue;
            int timeIndex = lines[0].Contains("-->", StringComparison.Ordinal) ? 0 : 1;
            if (timeIndex >= lines.Length || !TimeLine().IsMatch(lines[timeIndex])) throw new AppException("SUB-SYN-001", "자막 시간 문법을 읽지 못했다.");
            var m = TimeLine().Match(lines[timeIndex]);
            long start = ParseTime(m.Groups["start"].Value), end = ParseTime(m.Groups["end"].Value);
            string content = string.Join('\n', lines.Skip(timeIndex + 1));
            if (content.Any(c => char.IsControl(c) && c is not ('\n' or '\t'))) throw new AppException("SUB-ENC-001", "허용되지 않은 제어 문자다.");
            cues.Add(new($"c{cues.Count + 1:000000}", start, end, content, OriginalStartMs: start, OriginalEndMs: end));
        }
        if (cues.Count == 0) throw new AppException("SUB-TEXT-001", "자막에 발화 cue가 없다.");
        return new(Guid.NewGuid(), language, cues);
    }
    private static long ParseTime(string text)
    {
        var parts = text.Replace(',', '.').Split(':');
        if (parts.Length == 2) parts = ["00", ..parts];
        int h = int.Parse(parts[0], CultureInfo.InvariantCulture), min = int.Parse(parts[1], CultureInfo.InvariantCulture);
        decimal sec = decimal.Parse(parts[2], CultureInfo.InvariantCulture);
        if (min >= 60 || sec >= 60) throw new AppException("SUB-SYN-001", "시간 범위를 벗어났다.");
        return checked(h * 3600000L + min * 60000L + (long)(sec * 1000));
    }
}
public static class SrtParser { public static SubtitleDocument Parse(string text, string language = "und") => SubtitleParser.Parse(text, language, false); }
public static class WebVttParser { public static SubtitleDocument Parse(string text, string language = "und") => SubtitleParser.Parse(text, language, true); }
public record NormalizationChange(string CueId, string Before, string After, string Rule);
public static partial class SubtitleNormalizer
{
    [GeneratedRegex("<[^>]*>")] private static partial Regex Tags();
    public static (SubtitleDocument Document, IReadOnlyList<NormalizationChange> Changes) Normalize(SubtitleDocument document)
    {
        var changes = new List<NormalizationChange>();
        var result = document.Cues.Select(c =>
        {
            string text = System.Net.WebUtility.HtmlDecode(Tags().Replace(c.SourceText, "")).Trim();
            if (text != c.SourceText) changes.Add(new(c.Id, c.SourceText, text, "tags-whitespace-v1"));
            return c with { SourceText = text };
        }).ToList();
        for (int i = 1; i < result.Count; i++)
        {
            var prev = result[i - 1]; var current = result[i];
            if (current.StartMs < prev.EndMs && current.SourceText.StartsWith(prev.SourceText + " ", StringComparison.Ordinal))
            {
                var after = current.SourceText[(prev.SourceText.Length + 1)..];
                changes.Add(new(current.Id, current.SourceText, after, "rolling-prefix-v1"));
                result[i] = current with { SourceText = after };
            }
        }
        return (document with { Cues = result, Revision = document.Revision + (changes.Count > 0 ? 1 : 0) }, changes);
    }
}
public static class SubtitleValidator
{
    public static int Graphemes(string text) => new StringInfo(text.Replace("\n", "")).LengthInTextElements;
    public static ValidationReport Validate(SubtitleDocument document, long? durationMs = null, bool requireTranslation = false)
    {
        var issues = new List<ValidationIssue>();
        if (document.Cues.Count == 0) issues.Add(new("SUB-TEXT-001", Severity.Error, null, "빈 문서다."));
        if (document.Cues.Select(c => c.Id).Distinct().Count() != document.Cues.Count) issues.Add(new("SUB-ID-001", Severity.Error, null, "중복 cue ID다."));
        long previousStart = -1, previousEnd = -1;
        foreach (var c in document.Cues)
        {
            void Add(string rule, Severity severity, string message) => issues.Add(new(rule, severity, c.Id, message));
            if (c.StartMs < 0 || c.StartMs >= c.EndMs || c.StartMs < previousStart) Add("SUB-TIME-001", Severity.Error, "음수·역순·길이 0 시간이다.");
            if (durationMs.HasValue && c.EndMs > durationMs.Value + 100) Add("SUB-TIME-002", Severity.Error, "영상 길이를 초과한다.");
            if (c.StartMs < previousEnd) Add("SUB-TIME-003", Severity.Warning, "앞 cue와 겹친다.");
            if (previousEnd >= 0 && c.StartMs - previousEnd > 10000) Add("SUB-TIME-004", Severity.Info, "긴 공백이다. 무음 여부는 청취가 필요하다.");
            if (string.IsNullOrWhiteSpace(c.SourceText) || requireTranslation && (string.IsNullOrWhiteSpace(c.TranslatedText) || c.TranslationStale)) Add("SUB-TEXT-001", Severity.Error, "원문·번역 누락 또는 번역 재검토가 필요하다.");
            string text = c.TranslatedText ?? c.SourceText;
            if (text.Split('\n').Length > 2) Add("SUB-READ-001", Severity.Warning, "2줄을 초과한다.");
            double seconds = (c.EndMs - c.StartMs) / 1000d;
            if (seconds < .8 || seconds > 7) Add("SUB-READ-002", Severity.Warning, "표시 시간이 0.8~7초 밖이다.");
            if (seconds > 0 && Graphemes(text) / seconds > (document.Language.StartsWith("ko", StringComparison.Ordinal) ? 15 : 20)) Add("SUB-READ-003", Severity.Warning, "읽기 속도가 초기 프로필을 초과한다.");
            if (text.Split('\n').Any(l => Graphemes(l) > 42)) Add("SUB-READ-004", Severity.Warning, "줄당 42자를 초과한다.");
            previousStart = c.StartMs; previousEnd = c.EndMs;
        }
        if (!durationMs.HasValue) issues.Add(new("SUB-TIME-002", Severity.NotRun, null, "미디어 길이 미확인이다."));
        return new(document.Revision, issues);
    }
}
public static class SubtitleWriter
{
    public static string Write(SubtitleDocument document, bool vtt, bool translated = false, bool bilingual = false)
    {
        var report = SubtitleValidator.Validate(document, requireTranslation: translated || bilingual);
        if (report.HasErrors) throw new AppException("SUB-OUT-001", "오류를 교정한 뒤 내보내야 한다.");
        var output = new StringBuilder(vtt ? "WEBVTT\n\n" : "");
        int ordinal = 0;
        foreach (var c in document.Cues)
        {
            string text = bilingual ? c.SourceText + "\n" + c.TranslatedText : translated ? c.TranslatedText! : c.SourceText;
            text = text.Replace("-->", "→").Replace("\r", "");
            output.Append(++ordinal).Append('\n').Append(Time(c.StartMs, vtt)).Append(" --> ").Append(Time(c.EndMs, vtt)).Append('\n').Append(text).Append("\n\n");
        }
        var result = output.ToString();
        var reparsed = SubtitleParser.Parse(result, document.Language, vtt);
        if (reparsed.Cues.Count != document.Cues.Count || reparsed.Cues.Zip(document.Cues).Any(p => p.First.StartMs != p.Second.StartMs || p.First.EndMs != p.Second.EndMs || p.First.SourceText!=(bilingual?p.Second.SourceText+"\n"+p.Second.TranslatedText:translated?p.Second.TranslatedText:p.Second.SourceText)?.Replace("-->","→").Replace("\r",""))) throw new AppException("SUB-OUT-001", "출력 재검증이 실패했다.");
        return result;
    }
    public static string Time(long ms, bool vtt = false) => $"{ms / 3600000:00}:{ms / 60000 % 60:00}:{ms / 1000 % 60:00}{(vtt ? '.' : ',')}{ms % 1000:000}";
}
