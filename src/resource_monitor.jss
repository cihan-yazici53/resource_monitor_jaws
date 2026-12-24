; Resource Monitor - Main JAWS Script
; Full JAWS 2020-2027 port of NVDA Resource Monitor add-on (all features & 36 languages).

include "HjConst.jsh"
include "resource_monitor.jsh"
include "resource_monitor.jsm"

string function RMGetIniPath ()
return GetUserSettingsDirectory () + "\\" + RM_INI_FILE
endFunction

string function RMGetResultIniPath ()
return GetUserSettingsDirectory () + "\\" + RM_RESULT_INI_FILE
endFunction

string function RMGetUiIniPath ()
return GetUserSettingsDirectory () + "\\" + RM_UI_INI_FILE
endFunction

string function RMGetHelperPath ()
return GetUserSettingsDirectory () + "\\" + RM_HELPER_EXE
endFunction

string function RMGetJkmPath ()
return GetUserSettingsDirectory () + "\\" + RM_JKM_FILE
endFunction

string function RMGetJawsLang ()
if StringIsBlank (gsRMJawsLang) then
	let gsRMJawsLang = StringSegment (GetUserSettingsDirectory (), "\\", -1)
	if StringIsBlank (gsRMJawsLang) then
		let gsRMJawsLang = "enu"
	endIf
endIf
return gsRMJawsLang
endFunction

string function RMUiStr (string sKey, string sFallback)
var
	string sUiIni,
	string sVal
let sUiIni = RMGetUiIniPath ()
if FileExists (sUiIni) then
	let sVal = IniReadString ("UI", sKey, "", sUiIni)
	if ! StringIsBlank (sVal) then
		return sVal
	endIf
endIf
return sFallback
endFunction

string function RMFmt1 (string sTemplate, string sTok, string sVal)
return StringReplaceSubstrings (sTemplate, sTok, sVal)
endFunction

string function RMFmt2 (string sTemplate, string sTok1, string sVal1, string sTok2, string sVal2)
var string sOut
let sOut = StringReplaceSubstrings (sTemplate, sTok1, sVal1)
return StringReplaceSubstrings (sOut, sTok2, sVal2)
endFunction

int function RMEnsureShell ()
if ! goRMShell then
	let goRMShell = CreateObject ("WScript.Shell")
	if ! goRMShell then
		return false
	endIf
endIf
return true
endFunction

void function RMStartDaemon ()
var
	string sExe,
	string sCmd
let sExe = RMGetHelperPath ()
if ! FileExists (sExe) then
	return
endIf
if ! RMEnsureShell () then
	return
endIf
let sCmd = "\"" + sExe + "\" --daemon --ini \"" + RMGetIniPath () + "\" --ui-ini \"" + RMGetUiIniPath () + "\" --jaws-lang \"" + RMGetJawsLang () + "\""
goRMShell.Run (sCmd, 0, false)
endFunction

string function RMRunHelper (string sCommand)
var
	string sExe,
	string sResIni,
	string sCmdLine,
	string sStatus,
	string sText

let sExe = RMGetHelperPath ()
if ! FileExists (sExe) then
	SayMessage (OT_ERROR, msgRMHelperMissing)
	return ""
endIf
if ! RMEnsureShell () then
	SayMessage (OT_ERROR, RMUiStr ("HelperError", msgRMHelperError))
	return ""
endIf

let sResIni = RMGetResultIniPath ()
if sCommand == "all" then
	IniWriteString ("All", "Status", "PENDING", sResIni)
elif sCommand != "sync-ui" && sCommand != "cue-open" && sCommand != "cue-copy" then
	IniWriteString ("Result", "Status", "PENDING", sResIni)
	IniWriteString ("Result", "Text", "", sResIni)
endIf

let sCmdLine = "\"" + sExe + "\" --cmd " + sCommand + " --ini \"" + RMGetIniPath () + "\" --out \"" + sResIni + "\" --ui-ini \"" + RMGetUiIniPath () + "\" --jaws-lang \"" + RMGetJawsLang () + "\""
goRMShell.Run (sCmdLine, 0, true)

if sCommand == "sync-ui" || sCommand == "cue-open" || sCommand == "cue-copy" then
	return "OK"
elif sCommand == "all" then
	return IniReadString ("All", "Status", "", sResIni)
endIf

let sStatus = IniReadString ("Result", "Status", "", sResIni)
let sText = IniReadString ("Result", "Text", "", sResIni)
if sStatus != "OK" || StringIsBlank (sText) then
	return RMUiStr ("HelperError", msgRMHelperError)
endIf
return sText
endFunction

void function RMEnsureInitialized ()
if ! gbRMInitialized then
	let gbRMInitialized = true
	RMStartDaemon ()
endIf
endFunction

void function AutoStartEvent ()
AutoStartEvent ()
RMEnsureInitialized ()
endFunction

void function RMExecuteReport (string sCmd)
var
	int iRepeat,
	int iNow,
	int iElapsed,
	string sText,
	string sCopied

let iRepeat = IsSameScript ()
RMEnsureInitialized ()

if iRepeat > 0 && gsRMLastCmd == sCmd && ! StringIsBlank (gsRMLastText) then
	let iNow = GetTickCount ()
	let iElapsed = iNow - giRMLastTick
	if iElapsed >= 0 && iElapsed <= RM_REPEAT_CACHE_MS then
		CopyToClipboard (gsRMLastText)
		let sCopied = RMUiStr ("CopiedToClipboard", msgRMCopied)
		SayMessage (OT_USER_REQUESTED_INFORMATION, sCopied)
		BrailleMessage (sCopied)
		return
	endIf
endIf

if gbRMBusy then
	return
endIf
let gbRMBusy = true
let sText = RMRunHelper (sCmd)
let gbRMBusy = false

if StringIsBlank (sText) then
	return
endIf

let gsRMLastCmd = sCmd
let gsRMLastText = sText
let giRMLastTick = GetTickCount ()

if iRepeat > 0 then
	CopyToClipboard (sText)
	let sCopied = RMUiStr ("CopiedToClipboard", msgRMCopied)
	SayMessage (OT_USER_REQUESTED_INFORMATION, sCopied)
	BrailleMessage (sCopied)
else
	SayMessage (OT_USER_REQUESTED_INFORMATION, sText)
	BrailleMessage (sText)
endIf
endFunction

void function RMHandleSummary ()
RMExecuteReport ("summary")
endFunction

void function RMHandleProcessor ()
RMExecuteReport ("cpu")
endFunction

void function RMHandleMemory ()
RMExecuteReport ("ram")
endFunction

void function RMHandleDrives ()
RMExecuteReport ("drives")
endFunction

void function RMHandleWifi ()
RMExecuteReport ("wifi")
endFunction

void function RMHandleOsVersion ()
RMExecuteReport ("os")
endFunction

void function RMHandleUptime ()
RMExecuteReport ("uptime")
endFunction

void function RMHandleGpu ()
RMExecuteReport ("gpu")
endFunction

void function RMHandleGpuMemory ()
RMExecuteReport ("gpumem")
endFunction

void function RMHandleNetwork ()
RMExecuteReport ("network")
endFunction

void function RMHandlePower ()
RMExecuteReport ("power")
endFunction

void function RMHandleTopProcesses ()
RMExecuteReport ("topprocs")
endFunction

void function RMHandleHardwareTemps ()
RMExecuteReport ("temps")
endFunction

void function RMHandleFanSpeeds ()
RMExecuteReport ("fans")
endFunction

void function RMHandleExitLayer ()
RMEnsureInitialized ()
SayMessage (OT_USER_REQUESTED_INFORMATION, RMUiStr ("LayerExit", msgRMLayerExit))
endFunction

void function RMHandleLayerHelp ()
RMEnsureInitialized ()
SayMessage (OT_USER_REQUESTED_INFORMATION, RMUiStr ("LayerActive", msgRMLayerActive))
endFunction

void function RMHandleOpenDashboard ()
var
	string sResIni,
	string sUiIni,
	string sList,
	string sItem,
	string sLabel,
	string sRaw,
	string sCopyFmt,
	string sAllText,
	string sMsg,
	int iCount,
	int i,
	int iSel,
	int bLoop

let sResIni = RMGetResultIniPath ()
IniWriteString ("Diag", "Step", "1_EnteredDashboard", sResIni)
RMEnsureInitialized ()
StopSpeech ()
let sUiIni = RMGetUiIniPath ()
if ! FileExists (sUiIni) then
	RMRunHelper ("sync-ui")
endIf

let bLoop = true
while bLoop
	let bLoop = false
	IniWriteString ("Diag", "Step", "2_CallingHelperAll", sResIni)
	if RMRunHelper ("all") != "OK" then
		IniWriteString ("Diag", "Step", "2_HelperFailed", sResIni)
		SayMessage (OT_ERROR, RMUiStr ("HelperError", msgRMHelperError))
		return
	endIf

	let iCount = StringToInt (IniReadString ("All", "Count", "0", sResIni))
	if iCount <= 0 then
		IniWriteString ("Diag", "Step", "3_CountZero", sResIni)
		SayMessage (OT_ERROR, RMUiStr ("HelperError", msgRMHelperError))
		return
	endIf
	IniWriteString ("Diag", "Step", "4_ShowingDialog_" + IntToString (iCount), sResIni)
	let sCopyFmt = IniReadString ("All", "CopyFormat", "plain", sResIni)

	let sList = ""
	for i = 1 to iCount
		let sItem = IniReadString ("All", "Item" + IntToString (i), "", sResIni)
		if ! StringIsBlank (sList) then
			let sList = sList + LIST_ITEM_SEPARATOR
		endIf
		let sList = sList + sItem
	endFor
	let sList = sList + LIST_ITEM_SEPARATOR
		+ RMUiStr ("DashRefresh", msgRMDashRefresh) + LIST_ITEM_SEPARATOR
		+ RMUiStr ("DashCopyAll", msgRMDashCopyAll) + LIST_ITEM_SEPARATOR
		+ RMUiStr ("DashSettings", msgRMDashSettings)

	let iSel = DlgSelectItemInList (sList, RMUiStr ("AppTitle", msgRMAppTitle), false, 1)
	if iSel >= 1 && iSel <= iCount then
		let sRaw = IniReadString ("All", "Raw" + IntToString (iSel), "", sResIni)
		if StringIsBlank (sRaw) then
			let sRaw = IniReadString ("All", "Item" + IntToString (iSel), "", sResIni)
		endIf
		CopyToClipboard (sRaw)
		RMRunHelper ("cue-copy")
		let sMsg = RMFmt1 (RMUiStr ("DashCopiedItemFmt", msgRMDashCopiedItemFmt), "{text}", sRaw)
		let sMsg = StringReplaceSubstrings (sMsg, "%1", sRaw)
		SayMessage (OT_USER_REQUESTED_INFORMATION, sMsg)
		BrailleMessage (RMUiStr ("CopiedToClipboard", msgRMCopied))
	elif iSel == iCount + 1 then
		let bLoop = true
	elif iSel == iCount + 2 then
		let sAllText = ""
		if sCopyFmt == "markdown" then
			let sAllText = "# " + RMUiStr ("AppTitle", msgRMAppTitle) + "\r\n"
		endIf
		for i = 1 to iCount
			if sCopyFmt == "markdown" then
				let sLabel = IniReadString ("All", "Label" + IntToString (i), "", sResIni)
				let sRaw = IniReadString ("All", "Raw" + IntToString (i), "", sResIni)
				let sAllText = sAllText + "\r\n- **" + sLabel + ":** " + sRaw
			else
				let sItem = IniReadString ("All", "Item" + IntToString (i), "", sResIni)
				if ! StringIsBlank (sAllText) then
					let sAllText = sAllText + "\r\n"
				endIf
				let sAllText = sAllText + sItem
			endIf
		endFor
		CopyToClipboard (sAllText)
		RMRunHelper ("cue-copy")
		SayMessage (OT_USER_REQUESTED_INFORMATION, RMUiStr ("CopiedToClipboard", msgRMCopied))
		BrailleMessage (RMUiStr ("CopiedToClipboard", msgRMCopied))
	elif iSel == iCount + 3 then
		RMHandleOpenSettings ()
	endIf
endWhile
endFunction

; Settings & Shortcut Management

string function RMGetGpuTempDisplay (string sCode)
if sCode == "fahrenheit" then
	return RMUiStr ("GpuFahrenheit", msgRMGpuFahrenheit)
endIf
return RMUiStr ("GpuCelsius", msgRMGpuCelsius)
endFunction

string function RMGetWifiNotifyDisplay (string sCode)
if sCode == "off" then
	return RMUiStr ("WifiOff", msgRMWifiOff)
elif sCode == "message" then
	return RMUiStr ("WifiMessage", msgRMWifiMessage)
elif sCode == "sound" then
	return RMUiStr ("WifiSound", msgRMWifiSound)
endIf
return RMUiStr ("WifiBoth", msgRMWifiBoth)
endFunction

string function RMGetSizeUnitDisplay (string sCode)
if sCode == "traditional" then
	return RMUiStr ("SizeTraditional", msgRMSizeTraditional)
elif sCode == "verbose" then
	return RMUiStr ("SizeVerbose", msgRMSizeVerbose)
elif sCode == "iec" then
	return RMUiStr ("SizeIec", msgRMSizeIec)
elif sCode == "si" then
	return RMUiStr ("SizeSi", msgRMSizeSi)
endIf
return RMUiStr ("SizeAlternative", msgRMSizeAlternative)
endFunction

string function RMGetLanguageDisplay (string sCode)
var
	string sUiIni,
	int iCount,
	int i,
	string sC
if StringIsBlank (sCode) || StringLower (sCode) == "auto" then
	return RMUiStr ("LanguageAuto", msgRMLanguageAuto) + " (" + RMUiStr ("CurrentLanguageName", "English") + ")"
endIf
let sUiIni = RMGetUiIniPath ()
let iCount = StringToInt (IniReadString ("Languages", "Count", "0", sUiIni))
for i = 1 to iCount
	let sC = IniReadString ("Languages", "Code" + IntToString (i), "", sUiIni)
	if StringCompare (sC, sCode, false) == 0 then
		return IniReadString ("Languages", "Name" + IntToString (i), sCode, sUiIni)
	endIf
endFor
return sCode
endFunction

void function RMOpenLanguageDialog ()
var
	string sIni,
	string sUiIni,
	string sCur,
	string sList,
	int iCount,
	int i,
	int iDef,
	int iSel,
	string sCode,
	string sName,
	string sNewCode,
	string sNewName

let sIni = RMGetIniPath ()
let sUiIni = RMGetUiIniPath ()
let sCur = IniReadString (RM_INI_SECTION, "Language", RM_DEFAULT_LANGUAGE, sIni)
let sList = RMUiStr ("LanguageAuto", msgRMLanguageAuto)
let iDef = 1

let iCount = StringToInt (IniReadString ("Languages", "Count", "0", sUiIni))
for i = 1 to iCount
	let sCode = IniReadString ("Languages", "Code" + IntToString (i), "", sUiIni)
	let sName = IniReadString ("Languages", "Name" + IntToString (i), sCode, sUiIni)
	let sList = sList + LIST_ITEM_SEPARATOR + sName + " [" + sCode + "]"
	if StringCompare (sCode, sCur, false) == 0 then
		let iDef = i + 1
	endIf
endFor

let iSel = DlgSelectItemInList (sList, RMUiStr ("LanguageTitle", msgRMLanguageTitle), false, iDef)
if iSel == 0 then
	return
elif iSel == 1 then
	let sNewCode = "auto"
else
	let sNewCode = IniReadString ("Languages", "Code" + IntToString (iSel - 1), "auto", sUiIni)
endIf

IniWriteString (RM_INI_SECTION, "Language", sNewCode, sIni)
RMRunHelper ("sync-ui")
let sNewName = RMGetLanguageDisplay (sNewCode)
SayMessage (OT_USER_REQUESTED_INFORMATION, sNewName)
endFunction

void function RMOpenGpuTempDialog ()
var
	string sIni,
	string sCur,
	string sList,
	int iDef,
	int iSel,
	string sNewVal

let sIni = RMGetIniPath ()
let sCur = IniReadString (RM_INI_SECTION, "GpuTempUnit", RM_DEFAULT_GPU_TEMP, sIni)
let sList = RMUiStr ("GpuCelsius", msgRMGpuCelsius) + LIST_ITEM_SEPARATOR
	+ RMUiStr ("GpuFahrenheit", msgRMGpuFahrenheit)
if sCur == "fahrenheit" then
	let iDef = 2
else
	let iDef = 1
endIf

let iSel = DlgSelectItemInList (sList, RMUiStr ("GpuTempTitle", msgRMGpuTempTitle), false, iDef)
if iSel == 0 then
	return
elif iSel == 2 then
	let sNewVal = "fahrenheit"
else
	let sNewVal = "celsius"
endIf
IniWriteString (RM_INI_SECTION, "GpuTempUnit", sNewVal, sIni)
SayMessage (OT_USER_REQUESTED_INFORMATION, RMGetGpuTempDisplay (sNewVal))
endFunction

void function RMOpenWifiNotifyDialog ()
var
	string sIni,
	string sCur,
	string sList,
	int iDef,
	int iSel,
	string sNewVal

let sIni = RMGetIniPath ()
let sCur = IniReadString (RM_INI_SECTION, "WifiStatusNotification", RM_DEFAULT_WIFI_NOTIFY, sIni)
let sList = RMUiStr ("WifiOff", msgRMWifiOff) + LIST_ITEM_SEPARATOR
	+ RMUiStr ("WifiMessage", msgRMWifiMessage) + LIST_ITEM_SEPARATOR
	+ RMUiStr ("WifiSound", msgRMWifiSound) + LIST_ITEM_SEPARATOR
	+ RMUiStr ("WifiBoth", msgRMWifiBoth)

if sCur == "off" then
	let iDef = 1
elif sCur == "message" then
	let iDef = 2
elif sCur == "sound" then
	let iDef = 3
else
	let iDef = 4
endIf

let iSel = DlgSelectItemInList (sList, RMUiStr ("WifiNotifyTitle", msgRMWifiNotifyTitle), false, iDef)
if iSel == 0 then
	return
elif iSel == 1 then
	let sNewVal = "off"
elif iSel == 2 then
	let sNewVal = "message"
elif iSel == 3 then
	let sNewVal = "sound"
else
	let sNewVal = "both"
endIf
IniWriteString (RM_INI_SECTION, "WifiStatusNotification", sNewVal, sIni)
SayMessage (OT_USER_REQUESTED_INFORMATION, RMGetWifiNotifyDisplay (sNewVal))
endFunction

void function RMOpenSizeUnitDialog ()
var
	string sIni,
	string sCur,
	string sList,
	int iDef,
	int iSel,
	string sNewVal

let sIni = RMGetIniPath ()
let sCur = IniReadString (RM_INI_SECTION, "MemorySizeUnit", RM_DEFAULT_SIZE_UNIT, sIni)
let sList = RMUiStr ("SizeTraditional", msgRMSizeTraditional) + LIST_ITEM_SEPARATOR
	+ RMUiStr ("SizeAlternative", msgRMSizeAlternative) + LIST_ITEM_SEPARATOR
	+ RMUiStr ("SizeVerbose", msgRMSizeVerbose) + LIST_ITEM_SEPARATOR
	+ RMUiStr ("SizeIec", msgRMSizeIec) + LIST_ITEM_SEPARATOR
	+ RMUiStr ("SizeSi", msgRMSizeSi)

if sCur == "traditional" then
	let iDef = 1
elif sCur == "verbose" then
	let iDef = 3
elif sCur == "iec" then
	let iDef = 4
elif sCur == "si" then
	let iDef = 5
else
	let iDef = 2
endIf

let iSel = DlgSelectItemInList (sList, RMUiStr ("SizeUnitTitle", msgRMSizeUnitTitle), false, iDef)
if iSel == 0 then
	return
elif iSel == 1 then
	let sNewVal = "traditional"
elif iSel == 2 then
	let sNewVal = "alternative"
elif iSel == 3 then
	let sNewVal = "verbose"
elif iSel == 4 then
	let sNewVal = "iec"
else
	let sNewVal = "si"
endIf
IniWriteString (RM_INI_SECTION, "MemorySizeUnit", sNewVal, sIni)
SayMessage (OT_USER_REQUESTED_INFORMATION, RMGetSizeUnitDisplay (sNewVal))
endFunction

; Shortcut helpers for DEFAULT.JKM

string function RMNormalizeKeyString (string sRawKey)
var
	string sClean,
	int iCount,
	int i,
	string sToken,
	string sLow,
	string sOut

let sClean = StringReplaceSubstrings (sRawKey, " ", "")
if StringIsBlank (sClean) then
	return ""
endIf
let iCount = StringSegmentCount (sClean, "+")
let sOut = ""
for i = 1 to iCount
	let sToken = StringSegment (sClean, "+", i)
	let sLow = StringLower (sToken)
	if sLow == "ctrl" || sLow == "control" then
		let sToken = "Control"
	elif sLow == "alt" then
		let sToken = "Alt"
	elif sLow == "shift" then
		let sToken = "Shift"
	elif sLow == "win" || sLow == "windows" then
		let sToken = "Windows"
	elif sLow == "jawskey" then
		let sToken = "JAWSKey"
	elif sLow == "insert" || sLow == "ins" then
		let sToken = "Insert"
	endIf
	if ! StringIsBlank (sOut) then
		let sOut = sOut + "+"
	endIf
	let sOut = sOut + sToken
endFor
return sOut
endFunction

string function RMGetDefaultKeyForCmd (string sCmdKey, string sFallback)
var
	string sIni,
	string sVal
let sIni = RMGetIniPath ()
let sVal = IniReadString ("DefaultShortcuts", sCmdKey, "", sIni)
if ! StringIsBlank (sVal) then
	return sVal
endIf
return sFallback
endFunction

string function RMFindAssignedKeyInSection (string sSection, string sScriptName, string sJkmPath)
var
	string sKeys,
	int iCount,
	int i,
	string sKey,
	string sVal

let sKeys = IniReadSectionKeys (sSection, sJkmPath)
if StringIsBlank (sKeys) then
	return ""
endIf
let iCount = StringSegmentCount (sKeys, "|")
for i = 1 to iCount
	let sKey = StringSegment (sKeys, "|", i)
	if StringContains (sKey, "&") == 0 then
		let sVal = IniReadString (sSection, sKey, "", sJkmPath)
		if StringCompare (sVal, sScriptName, false) == 0 then
			return sKey
		endIf
	endIf
endFor
return ""
endFunction

string function RMFindLayerPrefixInSection (string sSection, string sJkmPath)
var
	string sKeys,
	int iCount,
	int i,
	string sKey,
	string sVal,
	int iAmp

let sKeys = IniReadSectionKeys (sSection, sJkmPath)
if StringIsBlank (sKeys) then
	return ""
endIf
let iCount = StringSegmentCount (sKeys, "|")
for i = 1 to iCount
	let sKey = StringSegment (sKeys, "|", i)
	let iAmp = StringContains (sKey, "&")
	if iAmp > 1 then
		let sVal = IniReadString (sSection, sKey, "", sJkmPath)
		if StringCompare (sVal, RM_SCRIPT_EXIT_LAYER, false) == 0
		|| StringCompare (sVal, RM_SCRIPT_LAYER_HELP, false) == 0 then
			return StringLeft (sKey, iAmp - 1)
		endIf
	endIf
endFor
return ""
endFunction

string function RMGetAssignedKey (string sScriptName, int bIsLayer)
var
	string sJkm,
	string sFound
let sJkm = RMGetJkmPath ()
if bIsLayer then
	let sFound = RMFindLayerPrefixInSection ("Common Keys", sJkm)
	if ! StringIsBlank (sFound) then return sFound endIf
	let sFound = RMFindLayerPrefixInSection ("Laptop Keys", sJkm)
	if ! StringIsBlank (sFound) then return sFound endIf
	let sFound = RMFindLayerPrefixInSection ("Desktop Keys", sJkm)
	if ! StringIsBlank (sFound) then return sFound endIf
else
	let sFound = RMFindAssignedKeyInSection ("Common Keys", sScriptName, sJkm)
	if ! StringIsBlank (sFound) then return sFound endIf
	let sFound = RMFindAssignedKeyInSection ("Laptop Keys", sScriptName, sJkm)
	if ! StringIsBlank (sFound) then return sFound endIf
	let sFound = RMFindAssignedKeyInSection ("Desktop Keys", sScriptName, sJkm)
	if ! StringIsBlank (sFound) then return sFound endIf
endIf
return RMUiStr ("ShortcutUnassigned", msgRMShortcutUnassigned)
endFunction

void function RMRemoveScriptKeysFromSection (string sSection, string sScriptName, string sJkmPath, int bLayerOnly)
var
	string sKeys,
	int iCount,
	int i,
	string sKey,
	string sVal,
	int bHasAmp

let sKeys = IniReadSectionKeys (sSection, sJkmPath)
if StringIsBlank (sKeys) then
	return
endIf
let iCount = StringSegmentCount (sKeys, "|")
for i = 1 to iCount
	let sKey = StringSegment (sKeys, "|", i)
	let bHasAmp = (StringContains (sKey, "&") > 0)
	if bLayerOnly == bHasAmp then
		let sVal = IniReadString (sSection, sKey, "", sJkmPath)
		if StringCompare (sVal, sScriptName, false) == 0 then
			IniRemoveKey (sSection, sKey, sJkmPath, true)
		endIf
	endIf
endFor
endFunction

void function RMRemoveAllLayerKeys (string sJkmPath)
var
	string sSec
let sSec = "Common Keys"
RMRemoveScriptKeysFromSection (sSec, RM_SCRIPT_SUMMARY, sJkmPath, true)
RMRemoveScriptKeysFromSection (sSec, RM_SCRIPT_CPU, sJkmPath, true)
RMRemoveScriptKeysFromSection (sSec, RM_SCRIPT_RAM, sJkmPath, true)
RMRemoveScriptKeysFromSection (sSec, RM_SCRIPT_DRIVES, sJkmPath, true)
RMRemoveScriptKeysFromSection (sSec, RM_SCRIPT_WIFI, sJkmPath, true)
RMRemoveScriptKeysFromSection (sSec, RM_SCRIPT_OS, sJkmPath, true)
RMRemoveScriptKeysFromSection (sSec, RM_SCRIPT_UPTIME, sJkmPath, true)
RMRemoveScriptKeysFromSection (sSec, RM_SCRIPT_GPU, sJkmPath, true)
RMRemoveScriptKeysFromSection (sSec, RM_SCRIPT_GPUMEM, sJkmPath, true)
RMRemoveScriptKeysFromSection (sSec, RM_SCRIPT_EXIT_LAYER, sJkmPath, true)
RMRemoveScriptKeysFromSection (sSec, RM_SCRIPT_LAYER_HELP, sJkmPath, true)
endFunction

void function RMWriteLayerBindingsForPrefix (string sPrefix, string sJkmPath)
IniWriteString ("Common Keys", sPrefix + "&Space*", RM_SCRIPT_SUMMARY, sJkmPath)
IniWriteString ("Common Keys", sPrefix + "&C*", RM_SCRIPT_CPU, sJkmPath)
IniWriteString ("Common Keys", sPrefix + "&M*", RM_SCRIPT_RAM, sJkmPath)
IniWriteString ("Common Keys", sPrefix + "&D*", RM_SCRIPT_DRIVES, sJkmPath)
IniWriteString ("Common Keys", sPrefix + "&W*", RM_SCRIPT_WIFI, sJkmPath)
IniWriteString ("Common Keys", sPrefix + "&O*", RM_SCRIPT_OS, sJkmPath)
IniWriteString ("Common Keys", sPrefix + "&U*", RM_SCRIPT_UPTIME, sJkmPath)
IniWriteString ("Common Keys", sPrefix + "&G*", RM_SCRIPT_GPU, sJkmPath)
IniWriteString ("Common Keys", sPrefix + "&Shift+G*", RM_SCRIPT_GPUMEM, sJkmPath)
IniWriteString ("Common Keys", sPrefix + "&Escape", RM_SCRIPT_EXIT_LAYER, sJkmPath)
IniWriteString ("Common Keys", sPrefix + "&Shift+Slash*", RM_SCRIPT_LAYER_HELP, sJkmPath)
endFunction

string function RMGetMirrorJawsKey (string sNormKey)
if StringContains (sNormKey, "Insert+") > 0 then
	return StringReplaceSubstrings (sNormKey, "Insert+", "JAWSKey+")
elif StringContains (sNormKey, "JAWSKey+") > 0 then
	return StringReplaceSubstrings (sNormKey, "JAWSKey+", "Insert+")
endIf
return ""
endFunction

void function RMSetShortcut (string sScriptName, string sNewKey, int bIsLayer, int bSkipReload)
var
	string sJkm,
	string sMirror

let sJkm = RMGetJkmPath ()
let sMirror = RMGetMirrorJawsKey (sNewKey)

if bIsLayer then
	RMRemoveAllLayerKeys (sJkm)
	RMWriteLayerBindingsForPrefix (sNewKey, sJkm)
	if ! StringIsBlank (sMirror) then
		RMWriteLayerBindingsForPrefix (sMirror, sJkm)
	endIf
else
	RMRemoveScriptKeysFromSection ("Common Keys", sScriptName, sJkm, false)
	RMRemoveScriptKeysFromSection ("Laptop Keys", sScriptName, sJkm, false)
	RMRemoveScriptKeysFromSection ("Classic Laptop Keys", sScriptName, sJkm, false)
	RMRemoveScriptKeysFromSection ("Desktop Keys", sScriptName, sJkm, false)
	IniWriteString ("Common Keys", sNewKey, sScriptName, sJkm)
	IniWriteString ("Desktop Keys", sNewKey, sScriptName, sJkm)
	IniWriteString ("Laptop Keys", sNewKey, sScriptName, sJkm)
	IniWriteString ("Classic Laptop Keys", sNewKey, sScriptName, sJkm)
	if ! StringIsBlank (sMirror) then
		IniWriteString ("Common Keys", sMirror, sScriptName, sJkm)
		IniWriteString ("Desktop Keys", sMirror, sScriptName, sJkm)
		IniWriteString ("Laptop Keys", sMirror, sScriptName, sJkm)
		IniWriteString ("Classic Laptop Keys", sMirror, sScriptName, sJkm)
	endIf
endIf

if ! bSkipReload then
	ReloadAllConfigs ()
endIf
endFunction

string function RMCheckKeyConflict (string sNewKey, string sTargetScript, string sJkmPath)
var
	string sVal,
	string sSection

let sSection = "Common Keys"
let sVal = IniReadString (sSection, sNewKey, "", sJkmPath)
if ! StringIsBlank (sVal) && StringCompare (sVal, sTargetScript, false) != 0 then
	return sVal
endIf
let sSection = "Laptop Keys"
let sVal = IniReadString (sSection, sNewKey, "", sJkmPath)
if ! StringIsBlank (sVal) && StringCompare (sVal, sTargetScript, false) != 0 then
	return sVal
endIf
let sSection = "Desktop Keys"
let sVal = IniReadString (sSection, sNewKey, "", sJkmPath)
if ! StringIsBlank (sVal) && StringCompare (sVal, sTargetScript, false) != 0 then
	return sVal
endIf
return ""
endFunction

void function RMPromptAndSetShortcut (string sScriptName, string sLabel, string sCurrentKey, int bIsLayer)
var
	string sInput,
	string sNorm,
	string sConflict,
	string sMsg,
	string sPrompt

if sCurrentKey == RMUiStr ("ShortcutUnassigned", msgRMShortcutUnassigned) then
	let sInput = ""
else
	let sInput = sCurrentKey
endIf

let sPrompt = RMFmt1 (RMUiStr ("ShortcutInputPromptFmt", msgRMShortcutInputPromptFmt), "{label}", sLabel)
let sPrompt = StringReplaceSubstrings (sPrompt, "%1", sLabel)
if InputBox (sPrompt, RMUiStr ("ShortcutInputTitle", msgRMShortcutInputTitle), sInput) then
	let sNorm = RMNormalizeKeyString (sInput)
	if StringIsBlank (sNorm)
	|| StringContains (sNorm, "=") > 0
	|| (StringContains (sNorm, "+") == 0 && StringContains (sNorm, "&") == 0) then
		SayMessage (OT_ERROR, RMUiStr ("ShortcutInvalid", msgRMShortcutInvalid))
		return
	endIf
	let sConflict = RMCheckKeyConflict (sNorm, sScriptName, RMGetJkmPath ())
	if ! StringIsBlank (sConflict) then
		let sMsg = RMFmt1 (RMUiStr ("ShortcutConflictFmt", msgRMShortcutConflictFmt), "{script}", sConflict)
		let sMsg = StringReplaceSubstrings (sMsg, "%1", sConflict)
		SayMessage (OT_ERROR, sMsg)
		return
	endIf
	RMSetShortcut (sScriptName, sNorm, bIsLayer, false)
	let sMsg = RMFmt2 (RMUiStr ("ShortcutSavedFmt", msgRMShortcutSavedFmt), "{label}", sLabel, "{key}", sNorm)
	let sMsg = FormatString (sMsg, sLabel, sNorm)
	SayMessage (OT_USER_REQUESTED_INFORMATION, sMsg)
endIf
endFunction

void function RMOpenShortcutsMenu ()
var
	string sKDash,
	string sKSet,
	string sK1,
	string sK2,
	string sK3,
	string sK4,
	string sK5,
	string sK6,
	string sK7,
	string sK8,
	string sK9,
	string sLDash,
	string sLSet,
	string sL1,
	string sL2,
	string sL3,
	string sL4,
	string sL5,
	string sL6,
	string sL7,
	string sL8,
	string sL9,
	string sList,
	int iSel

let sKDash = RMGetAssignedKey (RM_SCRIPT_DASHBOARD, false)
let sKSet = RMGetAssignedKey (RM_SCRIPT_SETTINGS, false)
let sK1 = RMGetAssignedKey (RM_SCRIPT_SUMMARY, false)
let sK2 = RMGetAssignedKey (RM_SCRIPT_CPU, false)
let sK3 = RMGetAssignedKey (RM_SCRIPT_RAM, false)
let sK4 = RMGetAssignedKey (RM_SCRIPT_DRIVES, false)
let sK5 = RMGetAssignedKey (RM_SCRIPT_WIFI, false)
let sK6 = RMGetAssignedKey (RM_SCRIPT_OS, false)
let sK7 = RMGetAssignedKey (RM_SCRIPT_UPTIME, false)
let sK8 = RMGetAssignedKey (RM_SCRIPT_GPU, false)
let sK9 = RMGetAssignedKey (RM_SCRIPT_GPUMEM, false)

let sLDash = RMUiStr ("CmdDashboard", msgRMCmdDashboard)
let sLSet = RMUiStr ("CmdSettings", msgRMCmdSettings)
let sL1 = RMUiStr ("CmdSummary", msgRMCmdSummary)
let sL2 = RMUiStr ("CmdCpu", msgRMCmdCpu)
let sL3 = RMUiStr ("CmdRam", msgRMCmdRam)
let sL4 = RMUiStr ("CmdDrives", msgRMCmdDrives)
let sL5 = RMUiStr ("CmdWifi", msgRMCmdWifi)
let sL6 = RMUiStr ("CmdOs", msgRMCmdOs)
let sL7 = RMUiStr ("CmdUptime", msgRMCmdUptime)
let sL8 = RMUiStr ("CmdGpu", msgRMCmdGpu)
let sL9 = RMUiStr ("CmdGpuMem", msgRMCmdGpuMem)

let sList = sLDash + ": " + sKDash + LIST_ITEM_SEPARATOR
	+ sLSet + ": " + sKSet + LIST_ITEM_SEPARATOR
	+ sL1 + ": " + sK1 + LIST_ITEM_SEPARATOR
	+ sL2 + ": " + sK2 + LIST_ITEM_SEPARATOR
	+ sL3 + ": " + sK3 + LIST_ITEM_SEPARATOR
	+ sL4 + ": " + sK4 + LIST_ITEM_SEPARATOR
	+ sL5 + ": " + sK5 + LIST_ITEM_SEPARATOR
	+ sL6 + ": " + sK6 + LIST_ITEM_SEPARATOR
	+ sL7 + ": " + sK7 + LIST_ITEM_SEPARATOR
	+ sL8 + ": " + sK8 + LIST_ITEM_SEPARATOR
	+ sL9 + ": " + sK9 + LIST_ITEM_SEPARATOR
	+ RMUiStr ("ShortcutReset", msgRMShortcutReset)

let iSel = DlgSelectItemInList (sList, RMUiStr ("ShortcutsTitle", msgRMShortcutsTitle), false)
if iSel == 1 then
	RMPromptAndSetShortcut (RM_SCRIPT_DASHBOARD, sLDash, sKDash, false)
elif iSel == 2 then
	RMPromptAndSetShortcut (RM_SCRIPT_SETTINGS, sLSet, sKSet, false)
elif iSel == 3 then
	RMPromptAndSetShortcut (RM_SCRIPT_SUMMARY, sL1, sK1, false)
elif iSel == 4 then
	RMPromptAndSetShortcut (RM_SCRIPT_CPU, sL2, sK2, false)
elif iSel == 5 then
	RMPromptAndSetShortcut (RM_SCRIPT_RAM, sL3, sK3, false)
elif iSel == 6 then
	RMPromptAndSetShortcut (RM_SCRIPT_DRIVES, sL4, sK4, false)
elif iSel == 7 then
	RMPromptAndSetShortcut (RM_SCRIPT_WIFI, sL5, sK5, false)
elif iSel == 8 then
	RMPromptAndSetShortcut (RM_SCRIPT_OS, sL6, sK6, false)
elif iSel == 9 then
	RMPromptAndSetShortcut (RM_SCRIPT_UPTIME, sL7, sK7, false)
elif iSel == 10 then
	RMPromptAndSetShortcut (RM_SCRIPT_GPU, sL8, sK8, false)
elif iSel == 11 then
	RMPromptAndSetShortcut (RM_SCRIPT_GPUMEM, sL9, sK9, false)
elif iSel == 12 then
	RMRemoveScriptKeysFromSection ("Common Keys", RM_SCRIPT_SUMMARY, RMGetJkmPath (), false)
	RMRemoveScriptKeysFromSection ("Common Keys", RM_SCRIPT_CPU, RMGetJkmPath (), false)
	RMRemoveScriptKeysFromSection ("Common Keys", RM_SCRIPT_RAM, RMGetJkmPath (), false)
	RMRemoveScriptKeysFromSection ("Common Keys", RM_SCRIPT_DRIVES, RMGetJkmPath (), false)
	RMRemoveScriptKeysFromSection ("Common Keys", RM_SCRIPT_WIFI, RMGetJkmPath (), false)
	RMRemoveScriptKeysFromSection ("Common Keys", RM_SCRIPT_OS, RMGetJkmPath (), false)
	RMRemoveScriptKeysFromSection ("Common Keys", RM_SCRIPT_UPTIME, RMGetJkmPath (), false)
	RMRemoveScriptKeysFromSection ("Common Keys", RM_SCRIPT_GPU, RMGetJkmPath (), false)
	RMRemoveScriptKeysFromSection ("Common Keys", RM_SCRIPT_GPUMEM, RMGetJkmPath (), false)
	RMRemoveAllLayerKeys (RMGetJkmPath ())
	RMSetShortcut (RM_SCRIPT_DASHBOARD, RMGetDefaultKeyForCmd ("Dashboard", "Alt+Shift+J"), false, true)
	RMSetShortcut (RM_SCRIPT_SETTINGS, RMGetDefaultKeyForCmd ("Settings", "Control+Alt+Shift+J"), false, false)
	SayMessage (OT_USER_REQUESTED_INFORMATION, RMUiStr ("ShortcutResetDone", msgRMShortcutResetDone))
endIf
endFunction

string function RMGetStateDisplay (string sVal)
if sVal == "0" then
	return RMUiStr ("StateOff", msgRMStateOff)
endIf
return RMUiStr ("StateOn", msgRMStateOn)
endFunction

string function RMGetVisibleItemKey (int iIdx)
if iIdx == 1 then return "Show_Summary"
elif iIdx == 2 then return "Show_Cpu"
elif iIdx == 3 then return "Show_Ram"
elif iIdx == 4 then return "Show_Drives"
elif iIdx == 5 then return "Show_Wifi"
elif iIdx == 6 then return "Show_Network"
elif iIdx == 7 then return "Show_Power"
elif iIdx == 8 then return "Show_TopProcs"
elif iIdx == 9 then return "Show_Os"
elif iIdx == 10 then return "Show_Uptime"
elif iIdx == 11 then return "Show_Gpu"
elif iIdx == 12 then return "Show_GpuMem"
elif iIdx == 13 then return "Show_HwTemps"
elif iIdx == 14 then return "Show_Fans"
endIf
return ""
endFunction

void function RMOpenVisibleItemsDialog ()
var
	string sIni,
	string sList,
	string sKey,
	string sVal,
	string sNext,
	int iSel,
	int iDef,
	int bLoop

let sIni = RMGetIniPath ()
let iDef = 1
let bLoop = true
while bLoop
	let bLoop = false
	let sList = RMUiStr ("CmdSummary", msgRMCmdSummary) + ": " + RMGetStateDisplay (IniReadString (RM_INI_SECTION, "Show_Summary", "1", sIni)) + LIST_ITEM_SEPARATOR
		+ RMUiStr ("CmdCpu", msgRMCmdCpu) + ": " + RMGetStateDisplay (IniReadString (RM_INI_SECTION, "Show_Cpu", "1", sIni)) + LIST_ITEM_SEPARATOR
		+ RMUiStr ("CmdRam", msgRMCmdRam) + ": " + RMGetStateDisplay (IniReadString (RM_INI_SECTION, "Show_Ram", "1", sIni)) + LIST_ITEM_SEPARATOR
		+ RMUiStr ("CmdDrives", msgRMCmdDrives) + ": " + RMGetStateDisplay (IniReadString (RM_INI_SECTION, "Show_Drives", "1", sIni)) + LIST_ITEM_SEPARATOR
		+ RMUiStr ("CmdWifi", msgRMCmdWifi) + ": " + RMGetStateDisplay (IniReadString (RM_INI_SECTION, "Show_Wifi", "1", sIni)) + LIST_ITEM_SEPARATOR
		+ RMUiStr ("CmdNetwork", msgRMCmdNetwork) + ": " + RMGetStateDisplay (IniReadString (RM_INI_SECTION, "Show_Network", "1", sIni)) + LIST_ITEM_SEPARATOR
		+ RMUiStr ("CmdPower", msgRMCmdPower) + ": " + RMGetStateDisplay (IniReadString (RM_INI_SECTION, "Show_Power", "1", sIni)) + LIST_ITEM_SEPARATOR
		+ RMUiStr ("CmdTopProcs", msgRMCmdTopProcs) + ": " + RMGetStateDisplay (IniReadString (RM_INI_SECTION, "Show_TopProcs", "1", sIni)) + LIST_ITEM_SEPARATOR
		+ RMUiStr ("CmdOs", msgRMCmdOs) + ": " + RMGetStateDisplay (IniReadString (RM_INI_SECTION, "Show_Os", "1", sIni)) + LIST_ITEM_SEPARATOR
		+ RMUiStr ("CmdUptime", msgRMCmdUptime) + ": " + RMGetStateDisplay (IniReadString (RM_INI_SECTION, "Show_Uptime", "1", sIni)) + LIST_ITEM_SEPARATOR
		+ RMUiStr ("CmdGpu", msgRMCmdGpu) + ": " + RMGetStateDisplay (IniReadString (RM_INI_SECTION, "Show_Gpu", "1", sIni)) + LIST_ITEM_SEPARATOR
		+ RMUiStr ("CmdGpuMem", msgRMCmdGpuMem) + ": " + RMGetStateDisplay (IniReadString (RM_INI_SECTION, "Show_GpuMem", "1", sIni)) + LIST_ITEM_SEPARATOR
		+ RMUiStr ("CmdTemps", msgRMCmdTemps) + ": " + RMGetStateDisplay (IniReadString (RM_INI_SECTION, "Show_HwTemps", "1", sIni)) + LIST_ITEM_SEPARATOR
		+ RMUiStr ("CmdFans", msgRMCmdFans) + ": " + RMGetStateDisplay (IniReadString (RM_INI_SECTION, "Show_Fans", "1", sIni))

	let iSel = DlgSelectItemInList (sList, RMUiStr ("VisibleTitle", msgRMVisibleTitle), false, iDef)
	if iSel >= 1 && iSel <= 14 then
		let sKey = RMGetVisibleItemKey (iSel)
		let sVal = IniReadString (RM_INI_SECTION, sKey, "1", sIni)
		if sVal == "0" then
			let sNext = "1"
		else
			let sNext = "0"
		endIf
		IniWriteString (RM_INI_SECTION, sKey, sNext, sIni)
		SayMessage (OT_USER_REQUESTED_INFORMATION, RMGetStateDisplay (sNext))
		let iDef = iSel
		let bLoop = true
	endIf
endWhile
endFunction

string function RMGetAlertDisplay (string sVal)
if StringIsBlank (sVal) || sVal == "0" then
	return RMUiStr ("AlertOff", msgRMAlertOff)
endIf
return "%" + sVal
endFunction

void function RMPickThreshold (string sIniKey, string sTitle, string sChoicesPipe)
var
	string sIni,
	string sCur,
	string sList,
	string sTok,
	int iCount,
	int i,
	int iDef,
	int iSel,
	string sNewVal

let sIni = RMGetIniPath ()
let sCur = IniReadString (RM_INI_SECTION, sIniKey, "0", sIni)
let sList = RMUiStr ("AlertOff", msgRMAlertOff)
let iDef = 1
let iCount = StringSegmentCount (sChoicesPipe, "|")
for i = 1 to iCount
	let sTok = StringSegment (sChoicesPipe, "|", i)
	let sList = sList + LIST_ITEM_SEPARATOR + "%" + sTok
	if sCur == sTok then
		let iDef = i + 1
	endIf
endFor

let iSel = DlgSelectItemInList (sList, sTitle, false, iDef)
if iSel == 0 then
	return
elif iSel == 1 then
	let sNewVal = "0"
else
	let sNewVal = StringSegment (sChoicesPipe, "|", iSel - 1)
endIf
IniWriteString (RM_INI_SECTION, sIniKey, sNewVal, sIni)
SayMessage (OT_USER_REQUESTED_INFORMATION, RMGetAlertDisplay (sNewVal))
endFunction

void function RMOpenAlertsDialog ()
var
	string sIni,
	string sRamVal,
	string sCpuVal,
	string sDiskVal,
	string sRamLine,
	string sCpuLine,
	string sDiskLine,
	string sList,
	int iSel,
	int bLoop

let sIni = RMGetIniPath ()
let bLoop = true
while bLoop
	let bLoop = false
	let sRamVal = RMGetAlertDisplay (IniReadString (RM_INI_SECTION, "AlertRamThreshold", "0", sIni))
	let sCpuVal = RMGetAlertDisplay (IniReadString (RM_INI_SECTION, "AlertCpuThreshold", "0", sIni))
	let sDiskVal = RMGetAlertDisplay (IniReadString (RM_INI_SECTION, "AlertDiskThreshold", "0", sIni))

	let sRamLine = RMFmt1 (RMUiStr ("AlertRamFmt", msgRMAlertRamFmt), "{val}", sRamVal)
	let sRamLine = StringReplaceSubstrings (sRamLine, "%1", sRamVal)
	let sCpuLine = RMFmt1 (RMUiStr ("AlertCpuFmt", msgRMAlertCpuFmt), "{val}", sCpuVal)
	let sCpuLine = StringReplaceSubstrings (sCpuLine, "%1", sCpuVal)
	let sDiskLine = RMFmt1 (RMUiStr ("AlertDiskFmt", msgRMAlertDiskFmt), "{val}", sDiskVal)
	let sDiskLine = StringReplaceSubstrings (sDiskLine, "%1", sDiskVal)

	let sList = sRamLine + LIST_ITEM_SEPARATOR + sCpuLine + LIST_ITEM_SEPARATOR + sDiskLine
	let iSel = DlgSelectItemInList (sList, RMUiStr ("AlertsTitle", msgRMAlertsTitle), false, 1)
	if iSel == 1 then
		RMPickThreshold ("AlertRamThreshold", sRamLine, "85|90|95")
		let bLoop = true
	elif iSel == 2 then
		RMPickThreshold ("AlertCpuThreshold", sCpuLine, "85|90|95")
		let bLoop = true
	elif iSel == 3 then
		RMPickThreshold ("AlertDiskThreshold", sDiskLine, "85|90|95")
		let bLoop = true
	endIf
endWhile
endFunction

string function RMGetCopyFormatDisplay (string sCode)
if sCode == "markdown" then
	return RMUiStr ("CopyFormatMarkdown", msgRMCopyFormatMarkdown)
endIf
return RMUiStr ("CopyFormatPlain", msgRMCopyFormatPlain)
endFunction

void function RMOpenCopyFormatDialog ()
var
	string sIni,
	string sCur,
	string sList,
	int iDef,
	int iSel,
	string sNewVal

let sIni = RMGetIniPath ()
let sCur = IniReadString (RM_INI_SECTION, "CopyFormat", "plain", sIni)
let sList = RMUiStr ("CopyFormatPlain", msgRMCopyFormatPlain) + LIST_ITEM_SEPARATOR
	+ RMUiStr ("CopyFormatMarkdown", msgRMCopyFormatMarkdown)
if sCur == "markdown" then
	let iDef = 2
else
	let iDef = 1
endIf
let iSel = DlgSelectItemInList (sList, RMUiStr ("CopyFormatTitle", msgRMCopyFormatTitle), false, iDef)
if iSel == 0 then
	return
elif iSel == 2 then
	let sNewVal = "markdown"
else
	let sNewVal = "plain"
endIf
IniWriteString (RM_INI_SECTION, "CopyFormat", sNewVal, sIni)
SayMessage (OT_USER_REQUESTED_INFORMATION, RMGetCopyFormatDisplay (sNewVal))
endFunction

void function RMHandleOpenSettings ()
var
	string sIni,
	string sLangVal,
	string sGpuVal,
	string sWifiVal,
	string sSizeVal,
	string sCopyFmtVal,
	string sSoundVal,
	string sMenuLang,
	string sMenuGpu,
	string sMenuWifi,
	string sMenuSize,
	string sMenuCopyFmt,
	string sMenuSound,
	string sMenuList,
	int iSel

RMEnsureInitialized ()
StopSpeech ()
RMRunHelper ("sync-ui")

let sIni = RMGetIniPath ()
let sLangVal = RMGetLanguageDisplay (IniReadString (RM_INI_SECTION, "Language", RM_DEFAULT_LANGUAGE, sIni))
let sGpuVal = RMGetGpuTempDisplay (IniReadString (RM_INI_SECTION, "GpuTempUnit", RM_DEFAULT_GPU_TEMP, sIni))
let sWifiVal = RMGetWifiNotifyDisplay (IniReadString (RM_INI_SECTION, "WifiStatusNotification", RM_DEFAULT_WIFI_NOTIFY, sIni))
let sSizeVal = RMGetSizeUnitDisplay (IniReadString (RM_INI_SECTION, "MemorySizeUnit", RM_DEFAULT_SIZE_UNIT, sIni))
let sCopyFmtVal = RMGetCopyFormatDisplay (IniReadString (RM_INI_SECTION, "CopyFormat", "plain", sIni))
if IniReadString (RM_INI_SECTION, "SoundEffects", "1", sIni) == "0" then
	let sSoundVal = RMUiStr ("SoundOff", msgRMSoundOff)
else
	let sSoundVal = RMUiStr ("SoundOn", msgRMSoundOn)
endIf

let sMenuLang = RMFmt1 (RMUiStr ("MenuLanguageFmt", msgRMMenuLanguageFmt), "{lang}", sLangVal)
let sMenuLang = StringReplaceSubstrings (sMenuLang, "%1", sLangVal)
let sMenuGpu = RMFmt1 (RMUiStr ("MenuGpuTempFmt", msgRMMenuGpuTempFmt), "{val}", sGpuVal)
let sMenuGpu = StringReplaceSubstrings (sMenuGpu, "%1", sGpuVal)
let sMenuWifi = RMFmt1 (RMUiStr ("MenuWifiNotifyFmt", msgRMMenuWifiNotifyFmt), "{val}", sWifiVal)
let sMenuWifi = StringReplaceSubstrings (sMenuWifi, "%1", sWifiVal)
let sMenuSize = RMFmt1 (RMUiStr ("MenuSizeUnitFmt", msgRMMenuSizeUnitFmt), "{val}", sSizeVal)
let sMenuSize = StringReplaceSubstrings (sMenuSize, "%1", sSizeVal)
let sMenuCopyFmt = RMFmt1 (RMUiStr ("MenuCopyFormatFmt", msgRMMenuCopyFormatFmt), "{val}", sCopyFmtVal)
let sMenuCopyFmt = StringReplaceSubstrings (sMenuCopyFmt, "%1", sCopyFmtVal)
let sMenuSound = RMFmt1 (RMUiStr ("MenuSoundEffectsFmt", msgRMMenuSoundEffectsFmt), "{val}", sSoundVal)
let sMenuSound = StringReplaceSubstrings (sMenuSound, "%1", sSoundVal)

let sMenuList = RMUiStr ("MenuRefresh", msgRMMenuRefresh) + LIST_ITEM_SEPARATOR
	+ sMenuLang + LIST_ITEM_SEPARATOR
	+ sMenuGpu + LIST_ITEM_SEPARATOR
	+ sMenuWifi + LIST_ITEM_SEPARATOR
	+ sMenuSize + LIST_ITEM_SEPARATOR
	+ RMUiStr ("MenuVisibleItems", msgRMMenuVisibleItems) + LIST_ITEM_SEPARATOR
	+ RMUiStr ("MenuAlerts", msgRMMenuAlerts) + LIST_ITEM_SEPARATOR
	+ sMenuCopyFmt + LIST_ITEM_SEPARATOR
	+ sMenuSound + LIST_ITEM_SEPARATOR
	+ RMUiStr ("MenuShortcuts", msgRMMenuShortcuts) + LIST_ITEM_SEPARATOR
	+ RMUiStr ("MenuLayerInfo", msgRMMenuLayerInfo)

let iSel = DlgSelectItemInList (sMenuList, RMUiStr ("SettingsMenuTitle", msgRMSettingsTitle), false)
if iSel == 1 then
	RMExecuteReport ("summary")
elif iSel == 2 then
	RMOpenLanguageDialog ()
elif iSel == 3 then
	RMOpenGpuTempDialog ()
elif iSel == 4 then
	RMOpenWifiNotifyDialog ()
elif iSel == 5 then
	RMOpenSizeUnitDialog ()
elif iSel == 6 then
	RMOpenVisibleItemsDialog ()
elif iSel == 7 then
	RMOpenAlertsDialog ()
elif iSel == 8 then
	RMOpenCopyFormatDialog ()
elif iSel == 9 then
	if IniReadString (RM_INI_SECTION, "SoundEffects", "1", sIni) == "0" then
		IniWriteString (RM_INI_SECTION, "SoundEffects", "1", sIni)
		RMRunHelper ("cue-open")
		SayMessage (OT_USER_REQUESTED_INFORMATION, RMUiStr ("SoundOn", msgRMSoundOn))
	else
		IniWriteString (RM_INI_SECTION, "SoundEffects", "0", sIni)
		SayMessage (OT_USER_REQUESTED_INFORMATION, RMUiStr ("SoundOff", msgRMSoundOff))
	endIf
elif iSel == 10 then
	RMOpenShortcutsMenu ()
elif iSel == 11 then
	SayMessage (OT_USER_REQUESTED_INFORMATION, RMUiStr ("LayerActive", msgRMLayerActive))
endIf
endFunction
