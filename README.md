# Resource Monitor (Kaynak İzleme) — JAWS for Windows Script

NVDA için geliştirilen **Resource Monitor** eklentisinin tüm özelliklerini, tüm dillerini (36 dil) ve arka plan Wi-Fi bildirimlerini **JAWS for Windows (2020 – 2027)** ortamına taşıyan eksiksiz JAWS script ve kurulum paketi.

## Varsayılan Kısayol Tuşları

Kurulum sırasında tüm kısayollar isteğe bağlı olarak özelleştirilebilir. Çakışmaları önlemek için varsayılan olarak tek bir ana kontrol paneli kısayolu atanır:

| Varsayılan Kısayol | Özellik |
|---|---|
| `Alt + Shift + J` | **Kaynak İzleme Kontrol Paneli:** Tüm canlı sistem kaynaklarını (Genel Özet, CPU + Model/GHz, RAM, Diskler, Wi-Fi, Kablolu/Aktif Ağ & Trafik, Güç & Pil, En Çok Kaynak Tüketen 3 Uygulama, Windows Sürümü, Çalışma Süresi, GPU + Fan %, GPU VRAM, Donanım Sıcaklıkları ve Fan Hızları [RPM / %]) yukarı/aşağı yön tuşlarıyla listeler; herhangi bir özelliğin üzerinde **Enter** tuşuna basıldığında o özelliğin detaylarını doğrudan panoya kopyalar. Liste içinden **Yenile**, **Tümünü Panoya Kopyala** ve **Ayarlar** seçeneklerine de erişilir. |
| `Control + Alt + Shift + J` | Doğrudan **Kaynak İzleme Ayarlar** menüsünü açar (Dil, Sıcaklık birimi °C/°F, Wi-Fi bildirimi, Boyut gösterimi, Listede gösterilecek öğeler, Arka plan eşik uyarıları, Kopyalama biçimi, Ses efektleri, Kısayollar). |

*(İsteğe bağlı olarak kurulumdaki **Kısayolları Özelleştir...** penceresinden veya Ayarlar menüsünden bireysel kaynak komutlarına da özel kısayollar atanabilir.)*

## Özellikler

* **Tam Çok Dilli Destek (36 Dil):** JAWS aktif dil klasörünü ve Windows dilini otomatik algılar; Ayarlar menüsünden veya kurulumdan dil değiştirilebilir (`en`, `tr`, `ar`, `bg`, `da`, `de`, `de_CH`, `es`, `es_CO`, `fa`, `fi`, `fr`, `gl`, `he`, `hr`, `hu`, `it`, `ja`, `kmr`, `ko`, `ne`, `nl`, `pl`, `pt_BR`, `pt_PT`, `ro`, `ru`, `sk`, `sl`, `sr`, `ta`, `uk`, `vi`, `zh_CN`, `zh_TW`, `an`).
* **Otomatik Wi-Fi Bildirimleri:** `wlanapi.dll` bildirimleri ile ağa bağlanma, bağlantı kesilmesi ve kablosuz bağdaştırıcı açma/kapama olaylarını anında sesli ve ses efektli (`connect.wav` / `disconnect.wav`) olarak bildirir.
* **Yönetici İzni Gerektirmeyen Sıcaklık ve Fan RPM Desteği:** NVIDIA/AMD GPU çekirdek, bellek (`Memory Junction` / `VR SoC`) sıcaklıklarını ve GPU fan hızlarını (`RPM` ve `%`) yönetici izni olmadan doğrudan okur; sistemde halihazırda `LibreHardwareMonitor` veya `OpenHardwareMonitor` WMI verisi varsa diğer donanım sıcaklıklarını ve sistem fanlarını da otomatik ekler.
* **Geniş JAWS Sürüm Desteği:** JAWS 2020'den JAWS 2027'ye kadar tüm sürümleri ve tüm JAWS dil klasörlerini destekler.
* **Esnek Kurulum (`ResourceMonitor_JAWS_Kurulum.exe`):**
  * Kurulu tüm JAWS sürümlerini ve dil klasörlerini otomatik bulur.
  * Kurulum sırasında kısayolları tuşa basarak veya yazarak özelleştirmeye izin verir.
  * Mevcut `DEFAULT.JSS`, `DEFAULT.jsb`, `DEFAULT.JKM`, `DEFAULT.JSD` dosyalarını `ResourceMonitor_Backup` altına yedekler ve hedef JAWS sürümünün kendi `scompile.exe` derleyicisiyle derler.
  * Komut satırı desteği: `--extract <klasör>`, `--silent`, `--uninstall`.
