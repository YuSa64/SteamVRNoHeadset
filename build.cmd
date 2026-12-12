@echo off
rem Builds with the C# compiler that ships with Windows. Nothing to install.
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /optimize+ /codepage:65001 ^
  /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll ^
  /out:"%~dp0SteamVRNoHeadset.exe" "%~dp0SteamVRNoHeadset.cs"
