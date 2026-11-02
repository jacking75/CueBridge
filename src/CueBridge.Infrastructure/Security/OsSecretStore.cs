using System.Runtime.InteropServices;
using System.Text;
using CueBridge.Application.Abstractions;
using CueBridge.Domain.Jobs;
using CueBridge.Domain.Common;
using CueBridge.Infrastructure.Processes;
namespace CueBridge.Infrastructure.Security;
public sealed class OsSecretStore(ProcessRunner runner, string servicePrefix = "CueBridge") : ISecretStore
{
    private readonly Dictionary<Provider,string> session = [];
    public bool SessionOnly { get; set; }
    public string Mode => SessionOnly ? "이번 실행 메모리에서만 사용" : OperatingSystem.IsWindows() ? "Windows Credential Manager" : OperatingSystem.IsMacOS() ? "macOS Keychain" : "Linux Secret Service (없으면 세션 모드 선택)";
    public async Task<string?> ReadAsync(Provider provider, CancellationToken ct)
    {
        if (SessionOnly) return session.GetValueOrDefault(provider);
        string target = servicePrefix + "/" + provider;
        if (OperatingSystem.IsWindows())
        {
            if (!CredRead(target,1,0,out var pointer)) return null;
            try { var credential = Marshal.PtrToStructure<Credential>(pointer); return Marshal.PtrToStringUni(credential.Blob,checked((int)credential.BlobSize/2)); } finally { CredFree(pointer); }
        }
        if(OperatingSystem.IsMacOS())return MacKeychain.Read(servicePrefix,provider.ToString());
        var result = await runner.RunAsync("secret-tool",["lookup","application",servicePrefix,"provider",provider.ToString()],null,TimeSpan.FromSeconds(30),ct);
        return result.ExitCode == 0 ? result.Output.TrimEnd('\r','\n') : null;
    }
    public async Task WriteAsync(Provider provider, string key, CancellationToken ct)
    {
        if (provider == Provider.None || string.IsNullOrWhiteSpace(key)) throw Errors.Selection("공급사와 API 키가 필요하다.");
        if (SessionOnly) { session[provider] = key; return; }
        string target = servicePrefix + "/" + provider;
        if (OperatingSystem.IsWindows())
        {
            IntPtr blob = Marshal.StringToCoTaskMemUni(key);
            try { var credential = new Credential { Type = 1, TargetName = target, BlobSize = (uint)Encoding.Unicode.GetByteCount(key), Blob = blob, Persist = 2, UserName = "CueBridge" }; if (!CredWrite(ref credential,0)) throw new AppException("SecretStore","Windows 자격 증명 저장이 거부되었다. 세션 모드를 사용할 수 있다."); }
            finally { Marshal.ZeroFreeCoTaskMemUnicode(blob); }
            return;
        }
        if (OperatingSystem.IsMacOS()) {MacKeychain.Write(servicePrefix,provider.ToString(),key);return;}
        var result = await runner.RunAsync("secret-tool",["store","--label=CueBridge","application",servicePrefix,"provider",provider.ToString()],null,TimeSpan.FromSeconds(30),ct,key + "\n");
        if (result.ExitCode != 0) throw new AppException("SecretStore","Secret Service 저장을 사용할 수 없다. 세션 모드를 선택해야 한다.");
    }
    public async Task DeleteAsync(Provider provider, CancellationToken ct)
    {
        session.Remove(provider); if (SessionOnly) return;
        if (OperatingSystem.IsWindows()) { CredDelete(servicePrefix + "/" + provider,1,0); return; }
        if(OperatingSystem.IsMacOS()){MacKeychain.Delete(servicePrefix,provider.ToString());return;}
        await runner.RunAsync("secret-tool",["clear","application",servicePrefix,"provider",provider.ToString()],null,TimeSpan.FromSeconds(30),ct);
    }
    [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)] private struct Credential
    {
        public uint Flags, Type; public string? TargetName, Comment; public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
        public uint BlobSize; public IntPtr Blob; public uint Persist, AttributeCount; public IntPtr Attributes; public string? TargetAlias, UserName;
    }
    [DllImport("advapi32.dll",EntryPoint="CredReadW",CharSet=CharSet.Unicode,SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)] private static extern bool CredRead(string target,uint type,uint flags,out IntPtr credential);
    [DllImport("advapi32.dll",EntryPoint="CredWriteW",CharSet=CharSet.Unicode,SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)] private static extern bool CredWrite(ref Credential credential,uint flags);
    [DllImport("advapi32.dll",EntryPoint="CredDeleteW",CharSet=CharSet.Unicode)] [return:MarshalAs(UnmanagedType.Bool)] private static extern bool CredDelete(string target,uint type,uint flags);
    [DllImport("advapi32.dll")] private static extern void CredFree(IntPtr pointer);
}
