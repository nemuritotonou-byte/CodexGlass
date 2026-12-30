$ref = @('/r:System.Runtime.WindowsRuntime.dll','/r:System.Runtime.InteropServices.WindowsRuntime.dll',"/r:$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\System.Runtime.dll")
$ref += @('Foundation','Graphics','System','UI','Storage') | ForEach-Object { "/r:$env:WINDIR\System32\WinMetadata\Windows.$_.winmd" }
$cc="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$ref += @('/unsafe','/utf8output','/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.Web.Extensions.dll')
