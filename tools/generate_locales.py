#!/usr/bin/env python3
"""
Generates src/LocaleData.generated.cs from all 35 NVDA Resource Monitor .po locale files
plus English base strings and JAWS UI strings, with full gettext plural rules.
"""

import glob
import os
import re

LOCALE_ROOT = r"D:\Kaynak\resourceMonitor\locale"
OUT_PATH = os.path.join(
    os.path.dirname(os.path.dirname(os.path.abspath(__file__))),
    "src",
    "LocaleData.generated.cs",
)

# Keys we extract from NVDA .po files
KEYS_SINGLE = [
    "Resource Monitor",
    "No authentication (Open)",
    "Connected to {}",
    "Disconnected from {}",
    "A wireless device has been enabled",
    "A wireless device has been disabled",
    "degrees Fahrenheit",
    "degrees Celsius",
    "{used} of {total} used ({percent}%)",
    "GPU &temperature unit:",
    "Celsius",
    "Fahrenheit",
    "&Wi-fi connect/disconnect status notification:",
    "off",
    "message",
    "sound",
    "message and sound",
    "Memory and disk size &notation:",
    "Traditional (K, M, G)",
    "Alternative (KB, MB, GB)",
    "Verbose (kilobytes, megabytes)",
    "IEC (Ki, Mi, Gi)",
    "SI decimal (K, M, G)",
    "{winVersion} ({cpuBit}) build {build}",
    "{ramPercent}% RAM used, CPU at {cpuPercent}%.",
    "Core {coreNumber}: {corePercent}%",
    "{avgLoad}% CPU load.",
    "{avgLoad}% average CPU load, {cores}.",
    "Physical: {physicalUsed} of {physicalTotal} used ({physicalPercent}%). ",
    "Virtual: {virtualUsed} of {virtualTotal} used ({virtualPercent}%).",
    "{driveName} (network drive): not available.",
    "network",
    "{driveName} ({driveType} drive): {usedSpace} of {totalSpace} used ({percent}%).",
    "No wireless devices",
    "Unable to get wireless information",
    "No wireless connections",
    "Connected to {}, signal strength: {}%, security type: {}",
    "Failed to get the system's uptime.",
    "GPU {gpuNumber}: usage {usage}%, temp {temperature}.",
    "No GPU information available.",
    "Unable to get GPU information.",
    "No GPU data available.",
    "Failed to get GPU information.",
    "GPU {gpuNumber}: {memoryInfo}.",
    "Unable to get GPU memory information.",
    "Failed to get GPU memory information.",
]

KEYS_PLURAL = [
    ("{days:d} day", "{days:d} days"),
    ("{hours:d} hour", "{hours:d} hours"),
    ("{minutes:d} minute", "{minutes:d} minutes"),
    ("{seconds:d} second", "{seconds:d} seconds"),
]

# Extra JAWS-specific UI strings (English default + Turkish + other common translations where available)
EXTRA_JAWS_STRINGS = {
    "en": {
        "Copied to clipboard": "Copied to clipboard.",
        "Clipboard copy failed": "Failed to copy to clipboard.",
        "Secure mode blocked": "GPU information is unavailable on secure screens.",
        "Helper error": "Unable to retrieve system resource information.",
        "Settings menu title": "Resource Monitor Settings",
        "Menu language": "Language: {lang}",
        "Menu gpu temp": "Temperature unit: {val}",
        "Menu wifi notify": "Wi-Fi status notification: {val}",
        "Menu size unit": "Memory and disk size notation: {val}",
        "Menu layer mode": "Command layer info",
        "Menu shortcuts": "Customize shortcuts",
        "Menu refresh": "Run system check now",
        "Language title": "Select Language",
        "Language auto": "Auto (JAWS / Windows)",
        "Setting saved": "{name}: {val}",
        "Shortcuts title": "Resource Monitor Shortcuts",
        "Shortcut unassigned": "Not assigned",
        "Shortcut item": "{label}: {key}",
        "Shortcut reset": "Reset all shortcuts to defaults",
        "Shortcut reset done": "All shortcuts have been reset to defaults.",
        "Shortcut input title": "Change Shortcut",
        "Shortcut input prompt": "Enter shortcut for {label} (example: Insert+Shift+1 or Control+Alt+R):",
        "Shortcut invalid": "Invalid shortcut format. Include at least one modifier such as Insert, JAWSKey, Control, Alt, or Shift.",
        "Shortcut conflict": "This shortcut is already assigned to: {script}",
        "Shortcut saved": "{label} shortcut changed to {key}.",
        "Layer active": "Resource Monitor command layer. Press Space, C, M, D, W, O, U, G, Shift+G, or Escape to exit.",
        "Layer exit": "Exited Resource Monitor command layer.",
        "Cmd summary": "Overall resource summary",
        "Cmd cpu": "Processor (CPU) load",
        "Cmd ram": "Memory (RAM and virtual)",
        "Cmd drives": "Disk / drive usage",
        "Cmd wifi": "Wi-Fi network status",
        "Cmd os": "Windows OS version",
        "Cmd uptime": "System uptime",
        "Cmd gpu": "GPU usage and temperature",
        "Cmd gpumem": "GPU memory (VRAM)",
        "Cmd layer": "Resource Monitor command layer",
        "Cmd settings": "Resource Monitor settings menu",
        "Cmd dashboard": "Resource Monitor dashboard dialog",
        "Dash refresh": "Refresh all values",
        "Dash copy all": "Copy all details to clipboard",
        "Dash settings": "Settings (Language, GPU unit, Wi-Fi, Size unit, Shortcuts)",
        "Dash copied item": "Copied to clipboard: {text}",
        "Cmd network": "Wired / active network and traffic",
        "Cmd power": "Power and battery status",
        "Cmd topprocs": "Top 3 resource-consuming apps",
        "Net no active": "No active network adapters",
        "Net format": "{name}: {speed}, IP {ip}, down {down}/s, up {up}/s",
        "Net format nospeed": "{name}: {speed}, IP {ip}",
        "Power desktop": "AC power (no battery), plan: {plan}",
        "Power battery": "{percent}% ({state}), {remaining}plan: {plan}",
        "Power plugged": "plugged in",
        "Power charging": "charging",
        "Power onbattery": "on battery",
        "Power remaining": "{hours}h {minutes}m remaining, ",
        "Top procs fmt": "Top RAM: {ram}. Top CPU: {cpu}.",
        "Top procs none": "No process data available.",
        "Menu visible items": "Visible dashboard items",
        "Menu alerts": "Background threshold alerts",
        "Menu copy format": "Copy format: {val}",
        "Menu sound effects": "Sound effects: {val}",
        "Visible title": "Toggle Dashboard Items",
        "Alerts title": "Background Threshold Alerts",
        "Alert ram fmt": "RAM alert threshold: {val}",
        "Alert cpu fmt": "Sustained CPU alert threshold: {val}",
        "Alert disk fmt": "Disk usage alert threshold: {val}",
        "Alert off": "Off",
        "Alert ram msg": "Warning: RAM usage reached {pct}%.",
        "Alert cpu msg": "Warning: CPU usage stayed above {pct}%.",
        "Alert disk msg": "Warning: Drive {drive} usage reached {pct}%.",
        "Copy format title": "Clipboard Copy Format",
        "Copy format plain": "Plain text",
        "Copy format markdown": "Markdown report",
        "Sound on": "On",
        "Sound off": "Off",
        "State on": "On",
        "State off": "Off",
        "Cmd temps": "Hardware temperatures (GPU / System)",
        "Cmd fans": "Fan speeds (RPM / %)",
        "Gpu fan part": ", fan {fan}%",
        "Sensor cpu label": "CPU",
        "Sensor ram label": "RAM",
        "Sensor disk label": "Disks",
        "Sensor gpu label": "GPU",
        "Sensor mb label": "System",
        "Sensor sys fans": "System fans",
        "Sensor gpu fans": "GPU fans",
        "Sensor none temp": "No temperature sensors detected.",
        "Sensor none fan": "No fan speed sensors detected.",
    },
    "tr": {
        "Copied to clipboard": "Panoya kopyalandı.",
        "Clipboard copy failed": "Panoya kopyalanamadı.",
        "Secure mode blocked": "Güvenli ekranlarda GPU bilgisi kullanılamaz.",
        "Helper error": "Sistem kaynak bilgileri alınamadı.",
        "Settings menu title": "Kaynak İzleme Ayarları",
        "Menu language": "Dil: {lang}",
        "Menu gpu temp": "Sıcaklık birimi: {val}",
        "Menu wifi notify": "Wi-Fi durum bildirimi: {val}",
        "Menu size unit": "Bellek ve disk boyutu gösterimi: {val}",
        "Menu layer mode": "Komut katmanı bilgisi",
        "Menu shortcuts": "Kısayol tuşlarını özelleştir",
        "Menu refresh": "Sistem özetini şimdi oku",
        "Language title": "Dil Seçimi",
        "Language auto": "Otomatik (JAWS / Windows)",
        "Setting saved": "{name}: {val}",
        "Shortcuts title": "Kaynak İzleme Kısayolları",
        "Shortcut unassigned": "Atanmamış",
        "Shortcut item": "{label}: {key}",
        "Shortcut reset": "Tüm kısayolları varsayılana sıfırla",
        "Shortcut reset done": "Tüm kısayollar varsayılana sıfırlandı.",
        "Shortcut input title": "Kısayol Değiştir",
        "Shortcut input prompt": "{label} için kısayol girin (örnek: Insert+Shift+1 veya Control+Alt+R):",
        "Shortcut invalid": "Geçersiz kısayol biçimi. En az bir değiştirici tuş (Insert, JAWSKey, Control, Alt veya Shift) kullanın.",
        "Shortcut conflict": "Bu kısayol şu komuta zaten atanmış: {script}",
        "Shortcut saved": "{label} kısayolu {key} olarak değiştirildi.",
        "Layer active": "Kaynak İzleme komut katmanı. Aralık, C, M, D, W, O, U, G, Shift+G veya çıkış için Escape tuşuna basın.",
        "Layer exit": "Kaynak İzleme komut katmanından çıkıldı.",
        "Cmd summary": "Genel kaynak özeti",
        "Cmd cpu": "İşlemci (CPU) yükü",
        "Cmd ram": "Bellek (RAM ve sanal bellek)",
        "Cmd drives": "Disk / sürücü kullanımı",
        "Cmd wifi": "Wi-Fi ağ durumu",
        "Cmd os": "Windows sürüm bilgisi",
        "Cmd uptime": "Sistem çalışma süresi",
        "Cmd gpu": "GPU kullanım ve sıcaklığı",
        "Cmd gpumem": "GPU belleği (VRAM)",
        "Cmd layer": "Kaynak İzleme komut katmanı",
        "Cmd settings": "Kaynak İzleme ayarlar menüsü",
        "Cmd dashboard": "Kaynak İzleme kontrol paneli penceresi",
        "Dash refresh": "Bilgileri yenile",
        "Dash copy all": "Tümünü panoya kopyala",
        "Dash settings": "Ayarlar (Dil, GPU birimi, Wi-Fi, Boyut birimi, Kısayollar)",
        "Dash copied item": "Panoya kopyalandı: {text}",
        "Cmd network": "Kablolu / aktif ağ ve anlık trafik",
        "Cmd power": "Güç ve pil durumu",
        "Cmd topprocs": "En çok kaynak tüketen ilk 3 uygulama",
        "Net no active": "Etkin ağ bağdaştırıcısı yok",
        "Net format": "{name}: {speed}, IP {ip}, indirme {down}/sn, yükleme {up}/sn",
        "Net format nospeed": "{name}: {speed}, IP {ip}",
        "Power desktop": "Şebeke gücü (pil yok), güç planı: {plan}",
        "Power battery": "%{percent} ({state}), {remaining}güç planı: {plan}",
        "Power plugged": "prize takılı",
        "Power charging": "şarj oluyor",
        "Power onbattery": "pilde",
        "Power remaining": "kalan {hours} sa {minutes} dk, ",
        "Top procs fmt": "En çok RAM: {ram}. En çok CPU: {cpu}.",
        "Top procs none": "İşlem verisi alınamadı.",
        "Menu visible items": "Listede gösterilecek öğeler",
        "Menu alerts": "Arka plan eşik uyarıları",
        "Menu copy format": "Kopyalama biçimi: {val}",
        "Menu sound effects": "Ses efektleri: {val}",
        "Visible title": "Liste Öğelerini Aç / Kapat",
        "Alerts title": "Arka Plan Eşik Uyarıları",
        "Alert ram fmt": "RAM uyarı eşiği: {val}",
        "Alert cpu fmt": "Sürekli CPU uyarı eşiği: {val}",
        "Alert disk fmt": "Disk doluluk uyarı eşiği: {val}",
        "Alert off": "Kapalı",
        "Alert ram msg": "Uyarı: RAM kullanımı yüzde {pct} seviyesine ulaştı.",
        "Alert cpu msg": "Uyarı: CPU kullanımı sürekli yüzde {pct} üzerinde.",
        "Alert disk msg": "Uyarı: {drive} sürücüsü doluluk oranı yüzde {pct} seviyesine ulaştı.",
        "Copy format title": "Panoya Kopyalama Biçimi",
        "Copy format plain": "Düz metin",
        "Copy format markdown": "Markdown raporu",
        "Sound on": "Açık",
        "Sound off": "Kapalı",
        "State on": "Açık",
        "State off": "Kapalı",
        "Cmd temps": "Donanım sıcaklıkları (GPU / Sistem)",
        "Cmd fans": "Fan hızları (RPM / %)",
        "Gpu fan part": ", fan %{fan}",
        "Sensor cpu label": "İşlemci",
        "Sensor ram label": "RAM",
        "Sensor disk label": "Diskler",
        "Sensor gpu label": "Ekran kartı",
        "Sensor mb label": "Sistem",
        "Sensor sys fans": "Sistem/kasa fanları",
        "Sensor gpu fans": "GPU fanları",
        "Sensor none temp": "Sıcaklık sensörü algılanmadı.",
        "Sensor none fan": "Fan dönüş hızı sensörü algılanmadı.",
    },
}

LANG_DISPLAY_NAMES = {
    "en": "English",
    "an": "Aragonés",
    "ar": "العربية",
    "bg": "Български",
    "da": "Dansk",
    "de": "Deutsch",
    "de_CH": "Deutsch (Schweiz)",
    "es": "Español",
    "es_CO": "Español (Colombia)",
    "fa": "فارسی",
    "fi": "Suomi",
    "fr": "Français",
    "gl": "Galego",
    "he": "עברית",
    "hr": "Hrvatski",
    "hu": "Magyar",
    "it": "Italiano",
    "ja": "日本語",
    "kmr": "Kurmancî",
    "ko": "한국어",
    "ne": "नेपाली",
    "nl": "Nederlands",
    "pl": "Polski",
    "pt_BR": "Português (Brasil)",
    "pt_PT": "Português (Portugal)",
    "ro": "Română",
    "ru": "Русский",
    "sk": "Slovenčina",
    "sl": "Slovenščina",
    "sr": "Српски",
    "ta": "தமிழ்",
    "tr": "Türkçe",
    "uk": "Українська",
    "vi": "Tiếng Việt",
    "zh_CN": "简体中文",
    "zh_TW": "繁體中文",
}

# Map JAWS 3-letter language folder names & Windows ISO codes to our locale key
JAWS_TO_LOCALE = {
    "enu": "en",
    "eng": "en",
    "ena": "en",
    "enc": "en",
    "ara": "ar",
    "arg": "ar",
    "are": "ar",
    "ari": "ar",
    "arj": "ar",
    "ark": "ar",
    "arl": "ar",
    "arm": "ar",
    "arn": "ar",
    "aro": "ar",
    "arq": "ar",
    "ars": "ar",
    "art": "ar",
    "ary": "ar",
    "bgr": "bg",
    "bul": "bg",
    "dan": "da",
    "deu": "de",
    "dea": "de",
    "del": "de",
    "dec": "de",
    "des": "de_CH",
    "esn": "es",
    "esp": "es",
    "esm": "es",
    "esa": "es",
    "eso": "es_CO",
    "esl": "es",
    "far": "fa",
    "fas": "fa",
    "fin": "fi",
    "fra": "fr",
    "frb": "fr",
    "frc": "fr",
    "frs": "fr",
    "frl": "fr",
    "glc": "gl",
    "heb": "he",
    "hrv": "hr",
    "hun": "hu",
    "ita": "it",
    "its": "it",
    "jpn": "ja",
    "kmr": "kmr",
    "kur": "kmr",
    "kor": "ko",
    "nep": "ne",
    "nld": "nl",
    "nlb": "nl",
    "plk": "pl",
    "pol": "pl",
    "ptb": "pt_BR",
    "ptg": "pt_PT",
    "por": "pt_PT",
    "rom": "ro",
    "ron": "ro",
    "rus": "ru",
    "sky": "sk",
    "slk": "sk",
    "slv": "sl",
    "srb": "sr",
    "sro": "sr",
    "srm": "sr",
    "srp": "sr",
    "tai": "ta",
    "tam": "ta",
    "trk": "tr",
    "tur": "tr",
    "ukr": "uk",
    "vit": "vi",
    "vie": "vi",
    "chs": "zh_CN",
    "zho": "zh_CN",
    "cht": "zh_TW",
}


def unescape_po(s: str) -> str:
    s = s.strip()
    if s.startswith('"') and s.endswith('"'):
        s = s[1:-1]
    out = []
    i = 0
    while i < len(s):
        ch = s[i]
        if ch == "\\" and i + 1 < len(s):
            nxt = s[i + 1]
            if nxt == "n":
                out.append("\n")
            elif nxt == "t":
                out.append("\t")
            elif nxt == "r":
                out.append("\r")
            elif nxt == '"':
                out.append('"')
            elif nxt == "\\":
                out.append("\\")
            else:
                out.append(nxt)
            i += 2
        else:
            out.append(ch)
            i += 1
    return "".join(out)


def parse_po(path: str):
    entries = []
    cur = {}
    state = None
    last_idx = None
    with open(path, "r", encoding="utf-8") as f:
        for raw in f:
            line = raw.strip()
            if not line:
                if cur:
                    entries.append(cur)
                    cur = {}
                state = None
                last_idx = None
                continue
            if line.startswith("#,"):
                if "fuzzy" in line:
                    cur["fuzzy"] = True
                continue
            if line.startswith("#"):
                continue
            if line.startswith("msgid_plural "):
                cur["msgid_plural"] = unescape_po(line[13:])
                state = "msgid_plural"
            elif line.startswith("msgid "):
                cur["msgid"] = unescape_po(line[6:])
                state = "msgid"
            elif line.startswith("msgstr["):
                m = re.match(r"msgstr\[(\d+)\]\s+(.*)", line)
                if m:
                    idx = int(m.group(1))
                    cur.setdefault("msgstr_plural", {})[idx] = unescape_po(m.group(2))
                    state = "msgstr_plural"
                    last_idx = idx
            elif line.startswith("msgstr "):
                cur["msgstr"] = unescape_po(line[7:])
                state = "msgstr"
            elif line.startswith('"') and state:
                val = unescape_po(line)
                if state == "msgstr_plural":
                    cur["msgstr_plural"][last_idx] += val
                else:
                    cur[state] += val
        if cur:
            entries.append(cur)
    return entries


def cs_str(s: str) -> str:
    return (
        '"'
        + s.replace("\\", "\\\\")
        .replace('"', '\\"')
        .replace("\r", "\\r")
        .replace("\n", "\\n")
        .replace("\t", "\\t")
        + '"'
    )


def strip_accel(s: str) -> str:
    # Remove single '&' hotkey marker used in wx/NVDA labels (e.g., "GPU &temperature unit:")
    return re.sub(r"&([A-Za-z0-9\u00C0-\u024F])", r"\1", s)


def main():
    locales = {"en": {"singles": {}, "plurals": {}, "plural_rule": "en"}}
    for k in KEYS_SINGLE:
        locales["en"]["singles"][k] = strip_accel(k)
    for k1, k2 in KEYS_PLURAL:
        locales["en"]["plurals"][k1] = [k1, k2]

    for po_path in sorted(glob.glob(os.path.join(LOCALE_ROOT, "*", "LC_MESSAGES", "nvda.po"))):
        lang = po_path.split(os.sep)[-3]
        entries = parse_po(po_path)
        singles = {}
        plurals = {}
        plural_rule = "en"
        for e in entries:
            msgid = e.get("msgid", "")
            if msgid == "":
                hdr = e.get("msgstr", "")
                m = re.search(r"Plural-Forms:\s*nplurals=(\d+);\s*plural=([^;\n]+)", hdr)
                if m:
                    npl = int(m.group(1))
                    expr = m.group(2).strip()
                    if npl == 1:
                        plural_rule = "one"
                    elif npl == 2 and "n > 1" in expr:
                        plural_rule = "gt1"
                    elif npl == 2 and "n==0 || n==1" in expr:
                        plural_rule = "01"
                    elif npl == 2:
                        plural_rule = "ne1"
                    elif lang == "ar":
                        plural_rule = "ar"
                    elif lang in ("hr", "ru", "sr", "uk"):
                        plural_rule = "slavic3"
                    elif lang == "pl":
                        plural_rule = "pl"
                    elif lang == "ro":
                        plural_rule = "ro"
                    elif lang == "sk":
                        plural_rule = "sk"
                    elif lang == "sl":
                        plural_rule = "sl"
                continue
            if e.get("fuzzy"):
                continue
            if "msgstr_plural" in e:
                mp = e["msgstr_plural"]
                if any(v for v in mp.values()):
                    max_i = max(mp.keys())
                    arr = [mp.get(i, "") for i in range(max_i + 1)]
                    plurals[msgid] = arr
            elif "msgstr" in e and e["msgstr"]:
                val = strip_accel(e["msgstr"])
                if lang == "tr" and msgid == "{avgLoad}% average CPU load, {cores}.":
                    # Clean obvious Crowdin typo "YUO{cores}" in tr nvda.po
                    val = val.replace("YUO{cores}", "{cores}")
                singles[msgid] = val

        # Inherit parent language fallback if regional variant is sparse (e.g. de_CH -> de, es_CO -> es)
        locales[lang] = {
            "singles": singles,
            "plurals": plurals,
            "plural_rule": plural_rule,
        }

    # Merge parent fallbacks for regional variants
    for child, parent in [("de_CH", "de"), ("es_CO", "es"), ("pt_PT", "pt_BR")]:
        if child in locales and parent in locales:
            for k, v in locales[parent]["singles"].items():
                locales[child]["singles"].setdefault(k, v)
            for k, v in locales[parent]["plurals"].items():
                locales[child]["plurals"].setdefault(k, v)
            if locales[child]["plural_rule"] == "en":
                locales[child]["plural_rule"] = locales[parent]["plural_rule"]

    lines = []
    lines.append("// Auto-generated by tools/generate_locales.py from NVDA Resource Monitor .po files.")
    lines.append("// Do not edit manually.")
    lines.append("using System;")
    lines.append("using System.Collections.Generic;")
    lines.append("")
    lines.append("namespace ResourceMonitorHelper")
    lines.append("{")
    lines.append("    internal static class LocaleData")
    lines.append("    {")
    lines.append("        internal sealed class LocalePack")
    lines.append("        {")
    lines.append("            public string Code;")
    lines.append("            public string DisplayName;")
    lines.append("            public string PluralRule;")
    lines.append("            public Dictionary<string, string> Singles = new Dictionary<string, string>(StringComparer.Ordinal);")
    lines.append("            public Dictionary<string, string[]> Plurals = new Dictionary<string, string[]>(StringComparer.Ordinal);")
    lines.append("            public Dictionary<string, string> Extra = new Dictionary<string, string>(StringComparer.Ordinal);")
    lines.append("        }")
    lines.append("")
    lines.append("        internal static readonly Dictionary<string, string> JawsToLocale = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)")
    lines.append("        {")
    for jk, lk in sorted(JAWS_TO_LOCALE.items()):
        lines.append(f"            {{ {cs_str(jk)}, {cs_str(lk)} }},")
    lines.append("        };")
    lines.append("")
    lines.append("        internal static readonly List<string> OrderedCodes = new List<string>")
    lines.append("        {")
    ordered = ["en", "tr"] + sorted(c for c in locales.keys() if c not in ("en", "tr"))
    for c in ordered:
        lines.append(f"            {cs_str(c)},")
    lines.append("        };")
    lines.append("")
    lines.append("        internal static int SelectPluralIndex(string rule, long n)")
    lines.append("        {")
    lines.append("            switch (rule)")
    lines.append("            {")
    lines.append("                case \"one\": return 0;")
    lines.append("                case \"gt1\": return (n > 1) ? 1 : 0;")
    lines.append("                case \"01\": return (n == 0 || n == 1) ? 1 : 0;")
    lines.append("                case \"ne1\": return (n != 1) ? 1 : 0;")
    lines.append("                case \"ar\":")
    lines.append("                    if (n == 0) return 0;")
    lines.append("                    if (n == 1) return 1;")
    lines.append("                    if (n == 2) return 2;")
    lines.append("                    if (n % 100 >= 3 && n % 100 <= 10) return 3;")
    lines.append("                    if (n % 100 >= 11 && n % 100 <= 99) return 4;")
    lines.append("                    return 5;")
    lines.append("                case \"slavic3\":")
    lines.append("                    if (n % 10 == 1 && n % 100 != 11) return 0;")
    lines.append("                    if (n % 10 >= 2 && n % 10 <= 4 && (n % 100 < 10 || n % 100 >= 20)) return 1;")
    lines.append("                    return 2;")
    lines.append("                case \"pl\":")
    lines.append("                    if (n == 1) return 0;")
    lines.append("                    if (n % 10 >= 2 && n % 10 <= 4 && (n % 100 < 12 || n % 100 > 14)) return 1;")
    lines.append("                    return 2;")
    lines.append("                case \"ro\":")
    lines.append("                    if (n == 1) return 0;")
    lines.append("                    if (n == 0 || (n % 100 >= 1 && n % 100 <= 19)) return 1;")
    lines.append("                    return 2;")
    lines.append("                case \"sk\":")
    lines.append("                    if (n == 1) return 0;")
    lines.append("                    if (n >= 2 && n <= 4) return 1;")
    lines.append("                    return 2;")
    lines.append("                case \"sl\":")
    lines.append("                    if (n % 100 == 1) return 0;")
    lines.append("                    if (n % 100 == 2) return 1;")
    lines.append("                    if (n % 100 == 3 || n % 100 == 4) return 2;")
    lines.append("                    return 3;")
    lines.append("                default: return (n != 1) ? 1 : 0;")
    lines.append("            }")
    lines.append("        }")
    lines.append("")
    lines.append("        internal static Dictionary<string, LocalePack> BuildLocales()")
    lines.append("        {")
    lines.append("            var dict = new Dictionary<string, LocalePack>(StringComparer.OrdinalIgnoreCase);")
    lines.append("            LocalePack p;")
    for code in ordered:
        loc = locales[code]
        disp = LANG_DISPLAY_NAMES.get(code, code)
        lines.append(f"            p = new LocalePack {{ Code = {cs_str(code)}, DisplayName = {cs_str(disp)}, PluralRule = {cs_str(loc['plural_rule'])} }};")
        for k, v in sorted(loc["singles"].items()):
            lines.append(f"            p.Singles[{cs_str(k)}] = {cs_str(v)};")
        for k, arr in sorted(loc["plurals"].items()):
            arr_s = ", ".join(cs_str(x) for x in arr)
            lines.append(f"            p.Plurals[{cs_str(k)}] = new string[] {{ {arr_s} }};")
        if code in EXTRA_JAWS_STRINGS:
            for ek, ev in sorted(EXTRA_JAWS_STRINGS[code].items()):
                lines.append(f"            p.Extra[{cs_str(ek)}] = {cs_str(ev)};")
        lines.append(f"            dict[{cs_str(code)}] = p;")
    lines.append("            return dict;")
    lines.append("        }")
    lines.append("    }")
    lines.append("}")

    with open(OUT_PATH, "w", encoding="utf-8-sig") as f:
        f.write("\r\n".join(lines) + "\r\n")
    print(f"Generated {OUT_PATH} with {len(ordered)} locales.")


if __name__ == "__main__":
    main()
