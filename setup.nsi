Unicode true
!include "MUI2.nsh"
Name "LocalShot"
OutFile "LocalShot-Setup-4.exe"
!define RUN_KEY "Software\Microsoft\Windows\CurrentVersion\Run"
!define START_CMD '"$INSTDIR\LocalShot.exe" --startup'
InstallDir "$LOCALAPPDATA\Programs\LocalShot"
RequestExecutionLevel user
!define MUI_ICON "LocalShot.ico"
!define MUI_UNICON "LocalShot.ico"
!define MUI_WELCOMEPAGE_TITLE "Установка LocalShot"
!define MUI_WELCOMEPAGE_TEXT "Нажмите Print Screen, чтобы выделить область экрана. Меню LocalShot открывается правой кнопкой мыши по значку в трее.$\r$\n$\r$\nЕсли LocalShot уже работает, закройте его через меню в трее перед установкой."
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\LocalShot.exe"
!define MUI_FINISHPAGE_RUN_TEXT "Запустить LocalShot сейчас"
!define MUI_FINISHPAGE_SHOWREADME ""
!define MUI_FINISHPAGE_SHOWREADME_FUNCTION EnableStartup
!define MUI_FINISHPAGE_SHOWREADME_TEXT "Запускать вместе с Windows"
!define MUI_FINISHPAGE_SHOWREADME_NOTCHECKED
!define MUI_PAGE_CUSTOMFUNCTION_SHOW ShowStartup
!define MUI_PAGE_CUSTOMFUNCTION_LEAVE LeaveStartup
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "Russian"
!define KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\LocalShot"
Function ShowStartup
 ReadRegStr $0 HKCU "${RUN_KEY}" "LocalShot"
 StrCmp $0 '${START_CMD}' owned
 StrCmp $0 "" end
 EnableWindow $mui.FinishPage.ShowReadme 0
 Return
 owned:
 SendMessage $mui.FinishPage.ShowReadme ${BM_SETCHECK} ${BST_CHECKED} 0
 end:
FunctionEnd
Function EnableStartup
 ReadRegStr $0 HKCU "${RUN_KEY}" "LocalShot"
 StrCmp $0 "" 0 end
 ClearErrors
 WriteRegStr HKCU "${RUN_KEY}" "LocalShot" '${START_CMD}'
 IfErrors 0 end
 MessageBox MB_ICONEXCLAMATION "Не удалось включить автозапуск. Попробуйте включить его через меню LocalShot в трее."
 end:
FunctionEnd
Function LeaveStartup
 SendMessage $mui.FinishPage.ShowReadme ${BM_GETCHECK} 0 0 $0
 StrCmp $0 ${BST_UNCHECKED} 0 end
 ReadRegStr $0 HKCU "${RUN_KEY}" "LocalShot"
 StrCmp $0 '${START_CMD}' 0 end
 ClearErrors
 DeleteRegValue HKCU "${RUN_KEY}" "LocalShot"
 IfErrors 0 end
 MessageBox MB_ICONEXCLAMATION "Не удалось отключить автозапуск. Откройте меню LocalShot в трее."
 end:
FunctionEnd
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
 ReadRegStr $0 HKCU "${RUN_KEY}" "LocalShot"
 StrCmp $0 '${START_CMD}' 0 +2
 DeleteRegValue HKCU "${RUN_KEY}" "LocalShot"
 Delete "$SMPROGRAMS\LocalShot.lnk"
 DeleteRegKey HKCU "${KEY}"
 Delete "$INSTDIR\Uninstall.exe"
 RMDir "$INSTDIR"
SectionEnd
