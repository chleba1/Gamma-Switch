Option Explicit
Dim shell, fs, scriptPath, powershell, command, result
Set shell = CreateObject("WScript.Shell")
Set fs = CreateObject("Scripting.FileSystemObject")
scriptPath = fs.BuildPath(fs.GetParentFolderName(WScript.ScriptFullName), "GammaSwitch.ps1")
powershell = shell.ExpandEnvironmentStrings("%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe")
command = Chr(34) & powershell & Chr(34) & " -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File " & Chr(34) & scriptPath & Chr(34)
If WScript.Arguments.Count > 0 Then
    If WScript.Arguments(0) = "--check" Then command = command & " -Check"
End If
result = shell.Run(command, 0, True)
WScript.Quit result
