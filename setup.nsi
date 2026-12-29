Unicode true
!include "MUI2.nsh"
Name "Таймер выключения"
OutFile "PowerTimer-Setup.exe"
InstallDir "$LOCALAPPDATA\Programs\PowerTimer"
RequestExecutionLevel user
ManifestDPIAware true
SetCompressor /SOLID lzma
!define KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\PowerTimer"
!define MUI_ICON "app.ico"
!define MUI_UNICON "app.ico"
!define MUI_FINISHPAGE_RUN "$INSTDIR\PowerTimer.exe"
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "Russian"

# ждём, пока запущенную программу закроют
!macro WaitClosed un
Function ${un}WaitClosed
  retry:
  IfFileExists "$INSTDIR\PowerTimer.exe" 0 done
  ClearErrors
  FileOpen $0 "$INSTDIR\PowerTimer.exe" a
  IfErrors 0 close
  MessageBox MB_RETRYCANCEL "Закройте «Таймер выключения» и нажмите «Повтор»." /SD IDCANCEL IDRETRY retry
  Abort
  close:
  FileClose $0
  done:
FunctionEnd
!macroend
!insertmacro WaitClosed ""
!insertmacro WaitClosed "un."

Section
  Call WaitClosed
  SetOutPath "$INSTDIR"
  File "PowerTimer.exe"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  CreateShortcut "$SMPROGRAMS\Таймер выключения.lnk" "$INSTDIR\PowerTimer.exe"
  CreateShortcut "$DESKTOP\Таймер выключения.lnk" "$INSTDIR\PowerTimer.exe"
  WriteRegStr HKCU "${KEY}" "DisplayName" "Таймер выключения"
  WriteRegStr HKCU "${KEY}" "DisplayIcon" "$INSTDIR\PowerTimer.exe"
  WriteRegStr HKCU "${KEY}" "DisplayVersion" "3.3"
  WriteRegStr HKCU "${KEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegDWORD HKCU "${KEY}" "NoModify" 1
  WriteRegDWORD HKCU "${KEY}" "NoRepair" 1
SectionEnd

Section "Uninstall"
  Call un.WaitClosed
  ExecWait '"$INSTDIR\PowerTimer.exe" /cancel'
  Delete "$INSTDIR\PowerTimer.exe"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
  Delete "$SMPROGRAMS\Таймер выключения.lnk"
  Delete "$DESKTOP\Таймер выключения.lnk"
  Delete "$LOCALAPPDATA\PowerTimer.txt"
  Delete "$LOCALAPPDATA\PowerTimerPlan.txt"
  DeleteRegValue HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "PowerTimer"
  DeleteRegKey HKCU "${KEY}"
SectionEnd
