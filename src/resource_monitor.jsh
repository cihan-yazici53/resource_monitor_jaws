; Resource Monitor - JAWS Script Header File
; Compatible with JAWS for Windows 2020 through 2027

const
	RM_INI_FILE = "resource_monitor.ini",
	RM_RESULT_INI_FILE = "resource_monitor_result.ini",
	RM_UI_INI_FILE = "resource_monitor_ui.ini",
	RM_HELPER_EXE = "resource_monitor_helper.exe",
	RM_JKM_FILE = "DEFAULT.JKM",
	RM_INI_SECTION = "Settings",

	RM_SCRIPT_SUMMARY = "RMAnnounceSummary",
	RM_SCRIPT_CPU = "RMAnnounceProcessor",
	RM_SCRIPT_RAM = "RMAnnounceMemory",
	RM_SCRIPT_DRIVES = "RMAnnounceDrives",
	RM_SCRIPT_WIFI = "RMAnnounceWifi",
	RM_SCRIPT_OS = "RMAnnounceOsVersion",
	RM_SCRIPT_UPTIME = "RMAnnounceUptime",
	RM_SCRIPT_GPU = "RMAnnounceGpu",
	RM_SCRIPT_GPUMEM = "RMAnnounceGpuMemory",
	RM_SCRIPT_TEMPS = "RMAnnounceTemps",
	RM_SCRIPT_FANS = "RMAnnounceFans",
	RM_SCRIPT_EXIT_LAYER = "RMExitLayer",
	RM_SCRIPT_LAYER_HELP = "RMLayerHelp",
	RM_SCRIPT_SETTINGS = "RMOpenSettings",
	RM_SCRIPT_DASHBOARD = "RMOpenDashboard",
	RM_SCRIPT_NETWORK = "RMAnnounceNetwork",
	RM_SCRIPT_POWER = "RMAnnouncePower",
	RM_SCRIPT_TOPPROCS = "RMAnnounceTopProcesses",

	RM_DEFAULT_GPU_TEMP = "celsius",
	RM_DEFAULT_WIFI_NOTIFY = "both",
	RM_DEFAULT_SIZE_UNIT = "alternative",
	RM_DEFAULT_LANGUAGE = "auto",
	RM_REPEAT_CACHE_MS = 2000

globals
	int gbRMInitialized,
	int gbRMBusy,
	object goRMShell,
	string gsRMJawsLang,
	string gsRMLastCmd,
	string gsRMLastText,
	int giRMLastTick
