using System.Runtime.InteropServices;
using System.Text;
using CueBridge.Domain.Common;
namespace CueBridge.Infrastructure.Security;
internal static class MacKeychain
{
    private const string Security="/System/Library/Frameworks/Security.framework/Security";
    public static string? Read(string service,string account)
    {
        var s=Encoding.UTF8.GetBytes(service);var a=Encoding.UTF8.GetBytes(account);
        int status=SecKeychainFindGenericPassword(IntPtr.Zero,(uint)s.Length,s,(uint)a.Length,a,out uint size,out IntPtr data,out IntPtr item);
        if(status==-25300)return null;if(status!=0)throw new AppException("SecretStore","Keychain 조회가 거부되거나 잠겨 있다. 세션 모드를 선택할 수 있다.");
        try{byte[] bytes=new byte[size];Marshal.Copy(data,bytes,0,checked((int)size));return Encoding.UTF8.GetString(bytes);}finally{SecKeychainItemFreeContent(IntPtr.Zero,data);if(item!=IntPtr.Zero)CFRelease(item);}
    }
    public static void Write(string service,string account,string key)
    {
        var s=Encoding.UTF8.GetBytes(service);var a=Encoding.UTF8.GetBytes(account);var password=Encoding.UTF8.GetBytes(key);
        try
        {
            int found=SecKeychainFindGenericPassword(IntPtr.Zero,(uint)s.Length,s,(uint)a.Length,a,out _,out IntPtr data,out IntPtr item);
            int status;
            if(found==0){SecKeychainItemFreeContent(IntPtr.Zero,data);try{status=SecKeychainItemModifyAttributesAndData(item,IntPtr.Zero,(uint)password.Length,password);}finally{CFRelease(item);}}
            else if(found==-25300){status=SecKeychainAddGenericPassword(IntPtr.Zero,(uint)s.Length,s,(uint)a.Length,a,(uint)password.Length,password,out IntPtr added);if(added!=IntPtr.Zero)CFRelease(added);}
            else status=found;
            if(status!=0)throw new AppException("SecretStore","Keychain 저장이 거부되었다. 세션 메모리 모드를 선택할 수 있다.");
        }
        finally{System.Security.Cryptography.CryptographicOperations.ZeroMemory(password);}
    }
    public static void Delete(string service,string account)
    {
        var s=Encoding.UTF8.GetBytes(service);var a=Encoding.UTF8.GetBytes(account);
        int status=SecKeychainFindGenericPassword(IntPtr.Zero,(uint)s.Length,s,(uint)a.Length,a,out _,out IntPtr data,out IntPtr item);
        if(status==-25300)return;if(status!=0)throw new AppException("SecretStore","Keychain 항목을 찾지 못했다.");
        SecKeychainItemFreeContent(IntPtr.Zero,data);try{if(SecKeychainItemDelete(item)!=0)throw new AppException("SecretStore","Keychain 항목을 삭제하지 못했다.");}finally{CFRelease(item);}
    }
    [DllImport(Security)]private static extern int SecKeychainFindGenericPassword(IntPtr keychain,uint serviceLength,byte[] service,uint accountLength,byte[] account,out uint passwordLength,out IntPtr passwordData,out IntPtr item);
    [DllImport(Security)]private static extern int SecKeychainAddGenericPassword(IntPtr keychain,uint serviceLength,byte[] service,uint accountLength,byte[] account,uint passwordLength,byte[] passwordData,out IntPtr item);
    [DllImport(Security)]private static extern int SecKeychainItemModifyAttributesAndData(IntPtr item,IntPtr attributes,uint length,byte[] data);
    [DllImport(Security)]private static extern int SecKeychainItemDelete(IntPtr item);
    [DllImport(Security)]private static extern int SecKeychainItemFreeContent(IntPtr attributes,IntPtr data);
    [DllImport("/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation")]private static extern void CFRelease(IntPtr item);
}
