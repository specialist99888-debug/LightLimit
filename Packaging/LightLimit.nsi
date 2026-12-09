Unicode true
RequestExecutionLevel user
SetCompressor /SOLID lzma
!include "MUI2.nsh"
Name "Предел света ${VERSION}"
OutFile "${OUTPUT_EXE}"
InstallDir "$LOCALAPPDATA\Programs\LightLimit\${VERSION}"
VIProductVersion "${VERSION}.0"
VIAddVersionKey "ProductName" "Предел света"
VIAddVersionKey "FileDescription" "Установка игры Предел света"
VIAddVersionKey "FileVersion" "${VERSION}"
VIAddVersionKey "LegalCopyright" "LightLimit"
!define MUI_FINISHPAGE_RUN "$INSTDIR\LightLimit.exe"
!define MUI_FINISHPAGE_RUN_TEXT "Запустить игру"
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "Russian"
Section
  SetShellVarContext current
  SetOutPath "$INSTDIR"
  File /r "${PAYLOAD}\*"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  CreateDirectory "$SMPROGRAMS\Предел света"
  CreateShortcut "$SMPROGRAMS\Предел света\Предел света ${VERSION}.lnk" "$INSTDIR\LightLimit.exe"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\LightLimit-${VERSION}" "DisplayName" "Предел света ${VERSION}"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\LightLimit-${VERSION}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\LightLimit-${VERSION}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
SectionEnd
Section "Uninstall"
  SetShellVarContext current
  !include "${REMOVE_LIST}"
  Delete "$SMPROGRAMS\Предел света\Предел света ${VERSION}.lnk"
  RMDir "$SMPROGRAMS\Предел света"
  DeleteRegKey HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\LightLimit-${VERSION}"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
SectionEnd
