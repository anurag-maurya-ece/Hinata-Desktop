using System.Diagnostics;
using Itachi.Core;
using Itachi.Core.Guardian;
using Itachi.Core.Mind;

namespace Itachi.Service;

public sealed partial class Assistant
{
    // Only these fixed templates are available to reasoning and voice tools.
    public Task<Reply> Device(string kind, int value, string trigger, string lang, Origin origin, bool tainted, CancellationToken token)
    {
        if (tainted) return Task.FromResult(new Reply("Ask me directly in a fresh request to change settings.", Ok:false));
        if (kind=="brightness" && value is >=0 and <=100)
            return Script($"(Get-WmiObject -Namespace root/wmi -Class WmiMonitorBrightnessMethods).WmiSetBrightness(1,{value})",
                trigger,lang,origin,token,"(Get-WmiObject -Namespace root/wmi -Class WmiMonitorBrightness).CurrentBrightness",value.ToString());
        if (kind=="wifi" && value is 0 or 1)
            return Script((value==1?"Enable":"Disable")+"-NetAdapter -Name 'Wi-Fi' -Confirm:$false -ErrorAction Stop",
                trigger,lang,origin,token,"(Get-NetAdapter -Name 'Wi-Fi').AdminStatus",value==1?"Up":"Down");
        return Task.FromResult(new Reply("Choose brightness from 0 to 100 or Wi-Fi on/off.",Ok:false));
    }

    Task<Reply> Script(string command,string trigger,string lang,Origin origin,CancellationToken token,string? check=null,string? expected=null)
    {
        // A single short printable line fits the approval panel without elision or bidi controls.
        if(command.Length is 0 or >160 || command.Any(ch=>ch<' ' || ch>'~'))
            return Task.FromResult(new Reply("Use one printable ASCII command of up to 160 characters.",Ok:false));
        return Act("command.run",new { command,check,expected },"Run Windows PowerShell",trigger,async ct =>
        {
            var result=await InvokePowerShell(command,ct);
            if(!result.ok) return new(false,"PowerShell failed. The change is unverified. Check your device and permissions.");
            if(check==null) return new(true,"PowerShell exited successfully. The requested effect is unverified.");
            await Task.Delay(650,ct);
            var actual=await InvokePowerShell(check,ct);
            if(!actual.ok || actual.output!=expected) return new(false,"I couldn't verify that change.");
            return new(true,expected is "Up" or "Down" ? $"Wi-Fi adapter is {expected}." : $"Brightness is {expected}%.",true);
        },lang,origin,detail:command+(check==null?"":"\nVerify: "+check),c:token);
    }

    static async Task<(bool ok,string output)> InvokePowerShell(string command,CancellationToken ct)
    {
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(TimeSpan.FromSeconds(30));
        var start=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe"))
        {
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,
            ArgumentList={"-NoLogo","-NoProfile","-NonInteractive","-Command",command}
        };
        ct.ThrowIfCancellationRequested();
        using var process=Process.Start(start) ?? throw new InvalidOperationException("PowerShell unavailable.");
        using var kill=limit.Token.Register(()=> { try { process.Kill(true); } catch(InvalidOperationException) {} catch(System.ComponentModel.Win32Exception) {} });
        var output=Drain(process.StandardOutput,limit.Token);
        var errors=Drain(process.StandardError,limit.Token);
        await process.WaitForExitAsync(limit.Token);
        await Task.WhenAll(output,errors);
        return (process.ExitCode==0 && errors.Result.Length==0,output.Result.Trim());

        static async Task<string> Drain(StreamReader stream,CancellationToken token)
        {
            var buffer=new char[2048]; string first="";
            while(await stream.ReadAsync(buffer.AsMemory(),token) is int n && n>0)
                if(first.Length==0) first=new string(buffer,0,n);
            return first;
        }
    }
}
