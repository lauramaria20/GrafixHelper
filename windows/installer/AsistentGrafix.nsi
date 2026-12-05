Unicode true
RequestExecutionLevel user
ManifestDPIAware true
CRCCheck force
SetCompressor /SOLID lzma

!include "MUI2.nsh"
!include "LogicLib.nsh"
!include "WinVer.nsh"
!include "WordFunc.nsh"

!define APP "Asistent Grafix"
!define MAIN_EXE "GrafixHelper.exe"
!define REMOVE_EXE "Dezinstaleaza.exe"
!define OWNER_FILE ".asistent-grafix"
!define OWNER "AsistentGrafix.Install"
!ifdef QA_ID
  !define INSTALL_ROOT "$TEMP\GrafixInstallerQA-${QA_ID}"
  !define INSTALL_PATH "${INSTALL_ROOT}\app"
  !define APP_MUTEX "Local\AsistentGrafix.Setup.QA.${QA_ID}"
  !define WINDOW_TITLE "Asistent Grafix QA ${QA_ID}"
  !define UNINSTALL_KEY "Software\GrafixHelper\InstallerChecks\${QA_ID}"
  !define START_LINK "${INSTALL_ROOT}\Start Menu\Asistent Grafix.lnk"
  !define DESKTOP_LINK "${INSTALL_ROOT}\Desktop\Asistent Grafix.lnk"
!else
  !define INSTALL_PATH "$LOCALAPPDATA\Programs\Asistent Grafix"
  !define APP_MUTEX "Local\AsistentGrafix.Setup"
  !define WINDOW_TITLE "${APP}"
  !define UNINSTALL_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\AsistentGrafix"
  !define START_LINK "$SMPROGRAMS\Asistent Grafix.lnk"
  !define DESKTOP_LINK "$DESKTOP\Asistent Grafix.lnk"
!endif

Name "${APP}"
OutFile "${SETUP_OUTPUT}"
InstallDir "${INSTALL_PATH}"
ShowInstDetails nevershow
ShowUninstDetails nevershow

!define MUI_ICON "${ICON_FILE}"
!define MUI_UNICON "${ICON_FILE}"
!define MUI_WELCOMEPAGE_TITLE "Instalați Asistent Grafix"
!define MUI_WELCOMEPAGE_TEXT "Asistentul pregătește documente pentru Gestix, Contix, Imobix și Salix.$\r$\n$\r$\nPachetul include componentele necesare asistentului și se instalează offline pentru utilizatorul curent. Documentele și setările existente sunt păstrate."
!define MUI_FINISHPAGE_TITLE "Asistent Grafix este instalat"
!define MUI_FINISHPAGE_TEXT "Găsiți Asistent Grafix pe desktop și în meniul Start."
!define MUI_FINISHPAGE_RUN "$INSTDIR\${MAIN_EXE}"
!define MUI_FINISHPAGE_RUN_TEXT "Deschide Asistent Grafix"

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "Romanian"

VIProductVersion "${APP_VERSION}.0"
VIAddVersionKey /LANG=${LANG_ROMANIAN} "ProductName" "${APP}"
VIAddVersionKey /LANG=${LANG_ROMANIAN} "FileDescription" "Instalare Asistent Grafix"
VIAddVersionKey /LANG=${LANG_ROMANIAN} "FileVersion" "${APP_VERSION}"
VIAddVersionKey /LANG=${LANG_ROMANIAN} "ProductVersion" "${APP_VERSION}"
VIAddVersionKey /LANG=${LANG_ROMANIAN} "CompanyName" "${APP}"
VIAddVersionKey /LANG=${LANG_ROMANIAN} "LegalCopyright" "© Asistent Grafix"

!macro GuardRunning
  System::Call 'kernel32::CreateMutexW(p 0, i 0, w "${APP_MUTEX}") p.r0 ?e'
  Pop $1
  ${If} $0 == 0
  ${OrIf} $1 == 183
    MessageBox MB_OK|MB_ICONEXCLAMATION "O altă instalare sau dezinstalare Asistent Grafix este în curs." /SD IDOK
    SetErrorLevel 2
    Abort
  ${EndIf}
  FindWindow $0 "" "${WINDOW_TITLE}"
  ${If} $0 != 0
    MessageBox MB_OK|MB_ICONEXCLAMATION "Închideți Asistent Grafix, apoi porniți din nou instalarea sau dezinstalarea." /SD IDOK
    SetErrorLevel 3
    Abort
  ${EndIf}
!macroend

!macro ReadOwnerMarker
  StrCpy $1 ""
  ClearErrors
  FileOpen $0 "$INSTDIR\${OWNER_FILE}" r
  ${IfNot} ${Errors}
    FileRead $0 $1
    FileClose $0
  ${EndIf}
!macroend

Function .onInit
  SetShellVarContext current
  StrCpy $INSTDIR "${INSTALL_PATH}"
  ${IfNot} ${AtLeastWin10}
    MessageBox MB_OK|MB_ICONEXCLAMATION "Această versiune necesită Windows 10 sau o versiune mai nouă." /SD IDOK
    SetErrorLevel 4
    Abort
  ${EndIf}
  ReadRegStr $0 HKLM "SOFTWARE\Microsoft\Windows NT\CurrentVersion" "CurrentBuildNumber"
  ${If} $0 < 14393
    MessageBox MB_OK|MB_ICONEXCLAMATION "Asistentul Grafix necesită Windows 10 versiunea 1607 sau o versiune mai nouă." /SD IDOK
    SetErrorLevel 4
    Abort
  ${EndIf}
  !insertmacro GuardRunning
  ${If} ${FileExists} "$INSTDIR\*.*"
    !insertmacro ReadOwnerMarker
    ${If} $1 != "${OWNER}"
      MessageBox MB_OK|MB_ICONEXCLAMATION "Dosarul de instalare conține deja alte fișiere. Instalarea s-a oprit." /SD IDOK
      SetErrorLevel 5
      Abort
    ${EndIf}
  ${EndIf}
  ReadRegStr $0 HKCU "${UNINSTALL_KEY}" "DisplayVersion"
  ${If} $0 != ""
    ${VersionCompare} "${APP_VERSION}" "$0" $1
    ${If} $1 == 2
      MessageBox MB_OK|MB_ICONEXCLAMATION "Este instalată o versiune mai nouă de Asistent Grafix." /SD IDOK
      SetErrorLevel 6
      Abort
    ${EndIf}
  ${EndIf}
FunctionEnd

Section "Asistent Grafix"
  ClearErrors
  SetOutPath "$INSTDIR"
  FileOpen $0 "$INSTDIR\${OWNER_FILE}" w
  ${If} ${Errors}
    SetErrorLevel 7
    Abort "Dosarul de instalare nu poate fi scris."
  ${EndIf}
  FileWrite $0 "${OWNER}"
  FileClose $0
  File /r "${PAYLOAD_DIR}\*"
  ${If} ${Errors}
    SetErrorLevel 8
    Abort "Unele fișiere nu au putut fi instalate. Închideți asistentul și încercați din nou."
  ${EndIf}
  !include "${REMOVE_LEGACY}"
  ${If} ${Errors}
    SetErrorLevel 14
    Abort "Unele fișiere din versiunea anterioară sunt în uz. Închideți asistentul și încercați din nou."
  ${EndIf}
  SetOutPath "$INSTDIR"
  WriteUninstaller "$INSTDIR\${REMOVE_EXE}"
  CreateShortCut "${START_LINK}" "$INSTDIR\${MAIN_EXE}" "" "$INSTDIR\${MAIN_EXE}" 0
  CreateShortCut "${DESKTOP_LINK}" "$INSTDIR\${MAIN_EXE}" "" "$INSTDIR\${MAIN_EXE}" 0
  ${If} ${Errors}
    SetErrorLevel 9
    Abort "Scurtăturile sau dezinstalarea nu au putut fi înregistrate."
  ${EndIf}
  WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayName" "${APP}"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayVersion" "${APP_VERSION}"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "Publisher" "${APP}"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayIcon" "$INSTDIR\${MAIN_EXE},0"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "UninstallString" '"$INSTDIR\${REMOVE_EXE}"'
  WriteRegStr HKCU "${UNINSTALL_KEY}" "QuietUninstallString" '"$INSTDIR\${REMOVE_EXE}" /S'
  WriteRegDWORD HKCU "${UNINSTALL_KEY}" "NoModify" 1
  WriteRegDWORD HKCU "${UNINSTALL_KEY}" "NoRepair" 1
  WriteRegDWORD HKCU "${UNINSTALL_KEY}" "EstimatedSize" ${PAYLOAD_KB}
  ${If} ${Errors}
    SetErrorLevel 10
    Abort "Windows nu a putut înregistra aplicația."
  ${EndIf}
SectionEnd

Function un.onInit
  SetShellVarContext current
  ${If} $INSTDIR != "${INSTALL_PATH}"
    SetErrorLevel 11
    Abort
  ${EndIf}
  !insertmacro GuardRunning
  !insertmacro ReadOwnerMarker
  ${If} $1 != "${OWNER}"
    SetErrorLevel 12
    Abort
  ${EndIf}
FunctionEnd

Section "Uninstall"
  ClearErrors
  !include "${REMOVE_FILES}"
  ${If} ${Errors}
    SetErrorLevel 13
    Abort "Unele fișiere sunt în uz. Închideți asistentul și încercați din nou."
  ${EndIf}
  !include "${REMOVE_DIRS}"
  Delete "${START_LINK}"
  Delete "${DESKTOP_LINK}"
  DeleteRegKey HKCU "${UNINSTALL_KEY}"
  Delete "$INSTDIR\${OWNER_FILE}"
  Delete "$INSTDIR\${REMOVE_EXE}"
  RMDir "$INSTDIR"
SectionEnd
