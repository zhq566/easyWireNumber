@echo off
setlocal
pushd "%~dp0" || exit /b 1
dotnet msbuild EPLAN.EplAddin.easyWireNumber.csproj /t:Rebuild /p:Configuration=Release /p:Platform=x64 /p:Optimize=true /v:minimal || goto fail
powershell -NoProfile -Command "$ErrorActionPreference='Stop'; $dll='bin/x64/Release/EPLAN.EplAddin.easyWireNumber.dll'; $v=[Reflection.AssemblyName]::GetAssemblyName((Resolve-Path $dll).Path).Version.ToString(3); [IO.Directory]::CreateDirectory('dist') | Out-Null; $zip='dist/easyWireNumber-'+$v+'-x64.zip'; Compress-Archive -LiteralPath $dll,'README.md' -DestinationPath $zip -Force; Get-FileHash -LiteralPath $zip | Format-List" || goto fail
popd
exit /b 0
:fail
popd
exit /b 1
