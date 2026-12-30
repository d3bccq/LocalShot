Unicode true
!include "MUI2.nsh"
Name "LocalShot"
OutFile "LocalShot-Setup-3.exe"
InstallDir "$LOCALAPPDATA\Programs\LocalShot"
RequestExecutionLevel user
!define MUI_ICON "LocalShot.ico"
!define MUI_UNICON "LocalShot.ico"
!define MUI_WELCOMEPAGE_TITLE "Установка LocalShot"
!define MUI_WELCOMEPAGE_TEXT "Нажмите Print Screen, чтобы выделить область экрана. Меню LocalShot открывается правой кнопкой мыши по значку в трее.$\r$\n$\r$\nЕсли LocalShot уже работает, закройте его через меню в трее перед установкой."
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\LocalShot.exe"
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "Russian"
!define KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\LocalShot"
Section
 SetOutPath "$INSTDIR"
 File "LocalShot.exe"
 WriteUninstaller "$INSTDIR\Uninstall.exe"
 CreateShortcut "$SMPROGRAMS\LocalShot.lnk" "$INSTDIR\LocalShot.exe"
 WriteRegStr HKCU "${KEY}" "DisplayName" "LocalShot"
 WriteRegStr HKCU "${KEY}" "DisplayIcon" "$INSTDIR\LocalShot.exe"
 WriteRegStr HKCU "${KEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
 WriteRegDWORD HKCU "${KEY}" "NoModify" 1
 WriteRegDWORD HKCU "${KEY}" "NoRepair" 1
SectionEnd
Section "Uninstall"
 retry:
 ClearErrors
 Delete "$INSTDIR\LocalShot.exe"
 IfErrors 0 done
 MessageBox MB_RETRYCANCEL "Закройте LocalShot через меню в трее и повторите попытку." IDRETRY retry
 Abort
 done:
 Delete "$SMPROGRAMS\LocalShot.lnk"
 DeleteRegKey HKCU "${KEY}"
 Delete "$INSTDIR\Uninstall.exe"
 RMDir "$INSTDIR"
SectionEnd
