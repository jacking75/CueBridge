using System.Globalization;
using Avalonia.Data.Converters;
using CueBridge.Domain.Jobs;
namespace CueBridge.Desktop.Services;
public sealed class StatusLabelConverter:IValueConverter
{
    public static string Label(object? value)=>value switch
    {
        Provider.Local=>"로컬 LLM (Ollama)",Provider.None=>"없음",Provider.OpenAI=>"OpenAI",Provider.Anthropic=>"Anthropic",
        JobKind.Subtitles=>"자막",JobKind.Video=>"영상",JobKind.Audio=>"오디오",JobKind.XMedia=>"X 이미지·동영상",
        JobState.Queued=>"대기",JobState.Preflighting=>"실행 준비 확인 중",JobState.Running=>"처리 중",JobState.PauseRequested=>"멈추는 중",JobState.Paused=>"일시정지",JobState.NeedsSelection=>"선택 필요",JobState.NeedsBudgetConfirmation=>"비용 확인 필요",JobState.RetryWaiting=>"재시도 대기",JobState.Interrupted=>"중단됨",JobState.Cancelling=>"취소 중",JobState.Cancelled=>"취소됨",JobState.Failed=>"실패",JobState.Completed=>"완료",JobState.CompletedWithWarnings=>"완료·경고",
        _=>value?.ToString()??""
    };
    public object? Convert(object? value,Type targetType,object? parameter,CultureInfo culture)=>Label(value);
    public object? ConvertBack(object? value,Type targetType,object? parameter,CultureInfo culture)=>Avalonia.Data.BindingOperations.DoNothing;
}
