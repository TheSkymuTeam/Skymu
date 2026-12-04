!define SOURCE_DIR "..\Skymu\bin\Release\win-arm64\publish"
!define PRODUCT_NAME "Skymu (BETA)"
!define PRODUCT_PUBLISHER "The Skymu Team"
!define PRODUCT_WEB_SITE "https://www.skymu.app"
!define PRODUCT_DIR_REGKEY "Software\Microsoft\Windows\CurrentVersion\App Paths\Skymu.exe"
!define PRODUCT_UNINST_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\${PRODUCT_NAME}"
!define PRODUCT_UNINST_ROOT_KEY "HKLM"

RequestExecutionLevel admin
!include "MUI2.nsh"
!include "LogicLib.nsh"
!include "nsDialogs.nsh"

!define MUI_ABORTWARNING
!define MUI_ICON "installer-beta.ico"
!define MUI_UNICON "installer-beta.ico"
!define MUI_HEADERIMAGE
!define MUI_HEADERIMAGE_BITMAP "header-beta.bmp"
!define MUI_HEADERIMAGE_BITMAP_STRETCH "AspectFitHeight"
!define MUI_WELCOMEFINISHPAGE_BITMAP "column-beta.bmp"

Function HideHeaderText
    GetDlgItem $0 $HWNDPARENT 1037
    ShowWindow $0 ${SW_HIDE}
    GetDlgItem $0 $HWNDPARENT 1038
    ShowWindow $0 ${SW_HIDE}
FunctionEnd

Function KillSkymuProcesses
    nsExec::ExecToLog 'taskkill /F /IM Skymu.exe'
FunctionEnd

!define MUI_PAGE_CUSTOMFUNCTION_SHOW HideHeaderText
!insertmacro MUI_PAGE_WELCOME
!define MUI_PAGE_CUSTOMFUNCTION_SHOW HideHeaderText
!insertmacro MUI_PAGE_LICENSE "license.txt"
!define MUI_PAGE_CUSTOMFUNCTION_SHOW HideHeaderText
!insertmacro MUI_PAGE_DIRECTORY
!define MUI_PAGE_CUSTOMFUNCTION_SHOW HideHeaderText
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\Skymu.exe"
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "English"

Function .onInit
    System::Call "kernel32::GetSystemWow64Directory(t .r0, i ${NSIS_MAX_STRLEN})"
    ${If} $0 != ""
        StrCpy $INSTDIR "$PROGRAMFILES64\Skymu"
    ${Else}
        StrCpy $INSTDIR "$PROGRAMFILES\Skymu"
    ${EndIf}
FunctionEnd

Name "${PRODUCT_NAME}"
OutFile ".\Skymu.Beta.Installer.ARM64.exe"
InstallDirRegKey HKLM "${PRODUCT_DIR_REGKEY}" ""
ShowInstDetails show
ShowUnInstDetails show

Section "Install"
    Call KillSkymuProcesses
	RMDir /r "$INSTDIR"
    SetOutPath "$INSTDIR"
    SetOverwrite on
    File /r "${SOURCE_DIR}\*"

    WriteIniStr "$INSTDIR\desktop.ini" ".ShellClassInfo" "IconFile" "$INSTDIR\Icons\skype-folder-aero.ico"
    WriteIniStr "$INSTDIR\desktop.ini" ".ShellClassInfo" "IconIndex" "0"
    CreateDirectory "$APPDATA\Skymu"
    WriteIniStr "$APPDATA\Skymu\desktop.ini" ".ShellClassInfo" "IconFile" "$INSTDIR\Icons\skype-folder-aero.ico"
    WriteIniStr "$APPDATA\Skymu\desktop.ini" ".ShellClassInfo" "IconIndex" "0"
    SetFileAttributes "$APPDATA\Skymu\desktop.ini" HIDDEN|SYSTEM
    SetFileAttributes "$APPDATA\Skymu" READONLY
    SetFileAttributes "$INSTDIR\desktop.ini" HIDDEN|SYSTEM
    SetFileAttributes "$INSTDIR" READONLY
    CreateDirectory "$SMPROGRAMS\Skymu"
    CreateShortCut "$SMPROGRAMS\Skymu\Skymu.lnk" "$INSTDIR\Skymu.exe"
    CreateShortCut "$DESKTOP\Skymu.lnk" "$INSTDIR\Skymu.exe"
    WriteIniStr "$INSTDIR\${PRODUCT_NAME}.url" "InternetShortcut" "URL" "${PRODUCT_WEB_SITE}"
    CreateShortCut "$SMPROGRAMS\Skymu\Website.lnk" "$INSTDIR\${PRODUCT_NAME}.url"
    CreateShortCut "$SMPROGRAMS\Skymu\Uninstall.lnk" "$INSTDIR\uninst.exe"
    WriteUninstaller "$INSTDIR\uninst.exe"
    WriteRegStr HKLM "${PRODUCT_DIR_REGKEY}" "" "$INSTDIR\Skymu.exe"
    WriteRegStr ${PRODUCT_UNINST_ROOT_KEY} "${PRODUCT_UNINST_KEY}" "DisplayName" "$(^Name)"
    WriteRegStr ${PRODUCT_UNINST_ROOT_KEY} "${PRODUCT_UNINST_KEY}" "UninstallString" "$INSTDIR\uninst.exe"
    WriteRegStr ${PRODUCT_UNINST_ROOT_KEY} "${PRODUCT_UNINST_KEY}" "DisplayIcon" "$INSTDIR\Skymu.exe"
    WriteRegStr ${PRODUCT_UNINST_ROOT_KEY} "${PRODUCT_UNINST_KEY}" "URLInfoAbout" "${PRODUCT_WEB_SITE}"
    WriteRegStr ${PRODUCT_UNINST_ROOT_KEY} "${PRODUCT_UNINST_KEY}" "Publisher" "${PRODUCT_PUBLISHER}"
SectionEnd

Function un.onUninstSuccess
    HideWindow
    MessageBox MB_ICONINFORMATION|MB_OK "$(^Name) was successfully removed from your computer."
FunctionEnd

Function un.onInit
    MessageBox MB_ICONQUESTION|MB_YESNO|MB_DEFBUTTON2 "Are you sure you want to completely remove $(^Name) and all of its components?" IDYES +2
    Abort
FunctionEnd

Section Uninstall
    Delete "$INSTDIR\uninst.exe"
    Delete "$INSTDIR\${PRODUCT_NAME}.url"
    Delete "$SMPROGRAMS\Skymu\Uninstall.lnk"
    Delete "$SMPROGRAMS\Skymu\Website.lnk"
    Delete "$DESKTOP\Skymu.lnk"
    Delete "$SMPROGRAMS\Skymu\Skymu.lnk"
    RMDir "$SMPROGRAMS\Skymu"
    RMDir /r "$INSTDIR"
    DeleteRegKey ${PRODUCT_UNINST_ROOT_KEY} "${PRODUCT_UNINST_KEY}"
    DeleteRegKey HKLM "${PRODUCT_DIR_REGKEY}"
    SetAutoClose true
SectionEnd
