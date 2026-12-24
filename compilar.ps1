# Crea Optimizador-Midori.exe con el compilador que trae Windows.
$d = "$PSScriptRoot\codigo"; $fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
& "$fw\csc.exe" /nologo /target:winexe /optimize+ /codepage:65001 "/out:$PSScriptRoot\Optimizador-Midori.exe" "/win32icon:$d\icono.ico" "/resource:$d\Ventana.xaml,Ventana.xaml" "/resource:$d\icono.ico,icono.ico" "/lib:$fw\WPF" /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Management.dll /r:System.ServiceProcess.dll /r:System.Xaml.dll /r:WindowsBase.dll /r:PresentationCore.dll /r:PresentationFramework.dll /r:UIAutomationTypes.dll "$d\Motor.cs" "$d\Ajustes.cs" "$d\Equipo.cs" "$d\Paginas.cs" "$d\Energia.cs" "$d\Textos.cs" "$d\Ojo.cs" "$d\Actualizar.cs" "$d\Ventana.cs"
exit $LASTEXITCODE
