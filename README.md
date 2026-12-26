**Türkçe** · [English](README.en.md)

# BoardRGB

Modern **Gigabyte / AORUS**, **ASUS**, **ASRock**, **MSI**, **Lenovo Legion** ve standart **HID LampArray** anakartlar ile kasa ARGB/RGB aydınlatması için sürücüsüz, tek dosyalı Windows kontrol aracı.

## Neden BoardRGB?

Anakart ve kasa aydınlatmasını yönetmek için çoğu zaman GCC, Armoury Crate, MSI Center ve Polychrome gibi arka planda sürekli RAM tüketen, ağ kullanıp veri toplayan üretici yazılımları ya da sistemde sürekli açık kalması gereken harici RGB araçları kullanılıyor. SMBus kullanan eski araçlar ise anti-cheat sistemleri ve Windows Defender ile çakışan çekirdek sürücüleri gerektiriyor.

- **Ayarla, Kaydet, İstersen Sil:** Mevcut alternatiflerin aksine aydınlatmanın korunması için bir uygulamanın sürekli arka planda çalışmasına veya sistemde kalmasına gerek yoktur. Ayarlar destekleyen anakartlarda doğrudan kontrolcünün donanım belleğine yazılır; sonrasında programı silseniz bile aydınlatmanız korunur. Otomatik başlatma kurulduğunda Hızlı Başlatma ve uyku dönüşlerinde de siyah komut satırı görünmeden sistem servisi gibi yalnızca açılış anında milisaniyelik çalışıp kapanır, arka planda sıfır kaynak tüketir.
- **Sıfır Kernel Sürücüsü:** Yalnızca standart Windows kullanıcı modu USB HID arayüzü `hid.dll` üzerinden çalışır. `WinRing0` benzeri çekirdek sürücüsü içermez; **Riot Vanguard, FACEIT AC, EAC, BattlEye, Windows Defender ve Çekirdek Yalıtımı** ile tam uyumludur.
- **Tek Dosya, Sıfır Bağımlılık:** Yaklaşık 118 KB boyutunda taşınabilir tek bir `.exe` dosyasıdır. Kaynak koddan derlemek için Visual Studio veya ek SDK gerekmez, doğrudan Windows ile derleyebilirsiniz.
- **Sıfır CPU Donanım Efektleri:** Anakart kontrolcüsünün donanımsal olarak desteklediği Sabit, Nefes, Yanıp Sönme, Çift Flaş, Renk Döngüsü, Dalga ve Kapalı efektlerini hız ve giriş bazlı renk seçenekleriyle doğrudan donanıma yazar.
- **İz Bırakmadan Temizlik:** Kurulum yapıldıysa arayüz üzerinden tüm ayarlar, kısayollar ve sistem kayıtları eksiksiz kaldırılır.

## İndirme

**[Releases](https://github.com/lastparody/boardrgb/releases)** sayfasından **`BoardRGB.exe`** dosyasını indirip açın. Kurulum gerektirmez.

## Kaynak Koddan Derleme ve Çalıştırma

Ek kurulum, Visual Studio veya .NET SDK gerekmez; doğrudan Windows ile kendiniz derleyebilirsiniz.

**Tek komutla derle ve aç:**

```powershell
irm https://raw.githubusercontent.com/lastparody/boardrgb/main/run.ps1 | iex
```

**ZIP indirip çalıştırmak için:** Repoyu indirip çıkardıktan sonra **`Build_and_Run.bat`** dosyasını açın. `dist\BoardRGB.exe` dosyasını yerel olarak derler ve arayüzü başlatır.

**Yalnızca derlemek için:**

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\build.ps1
```

**Manuel `csc.exe` komutu:**

```powershell
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /codepage:65001 /target:winexe /platform:anycpu /subsystemversion:6.00 /optimize+ /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /win32manifest:src\app.manifest /out:dist\BoardRGB.exe src\AssemblyInfo.cs src\HidNative.cs src\RgbModels.cs src\VendorControllers.cs src\RgbController.cs src\AppConfigAndTasks.cs src\MainForm.cs src\Program.cs
```

## Desteklenen Anakartlar

| Marka ve Kontrolcü | USB Kimliği | Kapsanan Seriler | Durum |
|---|---|---|---|
| **Gigabyte / AORUS:** ITE IT5702, IT8297, IT5711, IT8950, GC-USB | `0x048D`: `5702`, `8297`, `5711`, `8950`<br>`0x0414`: `A100` | Z390, bazı B365/B450, A520, B550, X570, A620, B650, X670, B840, B850, X870/E, B460-Z890, TRX40/50 | **Donanımda Doğrulandı** |
| **ASUS:** ROG, TUF, Prime, ProArt Aura USB | `0x0B05`: `18F3`, `1939`, `19AF`, `1AA6`, `1BED`<br>Adreslenebilir: `1867`, `1872`, `18A3`, `18A5`, `1889` | X570, B550, B650, X670, B850, X870, Z490, Z590, B660, Z690, B760, Z790, B860, Z890 | USB HID Protokolü |
| **ASRock:** Polychrome USB | `0x26CE`: `0x01A2`, `0x01A6` | USB HID kullanan B550, X570, B650, X670, B850, X870, Z590-Z890 ve DeskMini | USB HID Protokolü |
| **MSI:** Mystic Light USB | `0x1462` · ~95 doğrulanmış PID<br>`0x0DB0`: `0x0076` | Güvenlik listesindeki 112/162/185 bayt ve 761 bayt X870/B850/Z890 kartlar | Güvenlik Listeli USB HID |
| **Lenovo Legion:** Masaüstü | `0x17EF`: `0xC955` | Legion T5 / T7 masaüstü anakartları | USB HID Protokolü |
| **Evrensel HID LampArray** | `UsagePage 0x0059`, `Usage 0x0001` | Standart USB-IF LampArray kasa ve anakart kontrolcüleri, klavye ve fare hariç | USB-IF Standardı |

## Notlar

- **Ayarlar → Kişiselleştirme → Dinamik Aydınlatma** açıksa Windows anakart renklerini geri ezebilir; renkler sıfırlanıyorsa Dinamik Aydınlatma'yı kapatın.
- Yalnızca **SMBus / I2C** kullanan eski anakartlar kasıtlı olarak kapsam dışındadır; SMBus erişimi anti-cheat ve Windows Defender ile çakışan kernel sürücüsü gerektirir.
- **MSI Mystic Light** tarafında hatalı paket boyutuna bağlı MCU kilitlenme riski nedeniyle yalnızca doğrulanmış PID, tam paket boyutu ve minimum firmware kontrolünden geçen kartlara yazım yapılır; eşleşmeyen kartlara dokunulmaz.

---

<details>
<summary>Komut satırı parametreleri</summary>

```powershell
# Arayüzü aç
.\BoardRGB.exe

# Kayıtlı ayarı arka planda uygula
.\BoardRGB.exe --apply

# Renk, parlaklık, efekt modu ve hızı uygula ve kaydet
.\BoardRGB.exe --color FFFFFF --brightness 65 --mode static --save
.\BoardRGB.exe --color 00D4FF --brightness 80 --mode pulse --speed 6 --save
.\BoardRGB.exe --color 9D4EDD --brightness 80 --mode dflash --speed 5 --save
.\BoardRGB.exe --mode cycle --brightness 70 --speed 5 --save
.\BoardRGB.exe --off

# Donanım, Dinamik Aydınlatma ve durum bilgisi
.\BoardRGB.exe --info
.\BoardRGB.exe --status

# Kurulum, varsayılana sıfırlama ve temizleme
.\BoardRGB.exe --install-boot --color FFFFFF --brightness 65 --mode static --speed 5
.\BoardRGB.exe --reset-default
.\BoardRGB.exe --uninstall
.\BoardRGB.exe --uninstall-full
```

</details>

## Lisans

[MIT](LICENSE) · v2.0 · Özkan Tanrıkulu 2026
