@echo off
setlocal
cd /d "%~dp0"
set "csc=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%csc%" set "csc=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%csc%" (
  echo Install .NET Framework 4.8 and try again.
  exit /b 1
)
"%csc%" /nologo /target:winexe /optimize+ /out:RobloxNames.exe /reference:System.Net.Http.dll /reference:System.Web.Extensions.dll src\RobloxNames.cs
if errorlevel 1 exit /b 1
echo Built RobloxNames.exe
