# VRKO 3D Engine

🌐 **Site:** https://enro666.github.io/VRKO-3D-Engine/

C# ile yazılmış; OpenGL render, fizik motoru ve Python betik desteği olan 3D editör.
Arayüz Silk.NET + ImGui kullanır. Desteklenmesi hedeflenen sistemler: Windows ve Linux (64 bit).

## Kaynaktan çalıştırma
.NET 10 SDK ve OpenGL 3.3 destekli ekran kartı gerekir.

    dotnet run

## Dağıtım dosyası üretme
Windows'ta `derle.bat` dosyasına çift tıklayın. Çıktılar:

- `yayin/windows/VRKO_3D_ENGINE.exe`
- `yayin/linux/VRKO_3D_ENGINE`

Linux'ta çalıştırmadan önce izin verin:

    chmod +x VRKO_3D_ENGINE
    ./VRKO_3D_ENGINE

Linux'ta X11 (veya XWayland) ve OpenGL sürücüsü gerekir.

## Düzenleme
- Ctrl+Z geri alır; Ctrl+Y veya Ctrl+Shift+Z yineler.
- Delete seçili nesneyi siler, Ctrl+D çoğaltır.
- Boşluk: Play/Stop. Q / W / E / R: Tümü / Taşı / Döndür / Boyut. F: seçiliye odaklan.
- Ctrl+S kaydet, Ctrl+N yeni proje, Ctrl+O proje aç.
- Stop, sahneyi Play öncesine döndürür. Python kodları korunur.

## Python betikleri
Her nesnenin `on_update(obj, dt)` fonksiyonu Play sırasında her karede çalışır.

- Klavye: `input.IsDown("W")` tuş basılı mı, `input.WasPressed("Space")` bu karede basıldı mı, `input.Axis("A", "D")` -1, 0 veya 1 verir. Tuş adları: `A`-`Z`, `Space`, `Left`, `Right`, `Up`, `Down`, `Enter`, `ShiftLeft`, `1`-`9` gibi.
- `print(...)` çıktıları ve hatalar alttaki Konsol panelinde görünür.
- Play sırasında tuşlar oyuna gider. Durdurmak için Esc'ye basın.
- "Klavye örneği" düğmesi WASD ile hareket ve Boşluk ile zıplama kodunu ekler.

## Dışa aktarma
- **Oyunu dışa aktar:** `derle.bat` ile üretilen sürümde çalışır (`dotnet run` ile olmaz). `<Ad>/<Ad>.exe` ve `game/` klasörünü üretir; klasörün tamamını verin. Program yanındaki `game/project.vrko` dosyasını bulunca arayüzsüz, doğrudan oyun olarak açılır. Esc kapatır, F11 tam ekran yapar. Aynısı elle: `VRKO_3D_ENGINE --play <proje klasörü>`.
- **Unity'e aktar:** `<Ad>_Unity/Assets/VRKO` klasörünü Unity projenizin Assets klasörüne kopyalayın, menüden VRKO > Sahneyi Ice Aktar'ı seçin. Ayrıntılar paketteki `OKU_BENI.txt` dosyasında. Python betikleri Unity'de çalışmaz, referans olarak saklanır.

## 3D modeller
`.obj`, `.glb` ve `.gltf` yüklenir (konum, normal ve uv). Malzeme, doku ve animasyon yüklenmez; modele "Seçiliye görsel kapla" ile görsel verebilir, rengini Özellikler panelinden değiştirebilirsiniz. Sıkıştırılmış (Draco/meshopt) modeller desteklenmez. `.gltf` dosyasının `.bin` ve görselleri de projeye kopyalanır; tek dosya için `.glb` önerilir.

## Hiyerarşi
Özellikler panelindeki "Üst nesne" listesinden bir nesneyi başka bir nesneye bağlayın. Alt nesne üstünün konumunu, dönüşünü ve boyutunu izler; Sahne panelinde girintili görünür. Alt nesneler fiziğe katılmaz. Üst nesne silinirse altlar bağımsız kalır. Tek eksenli dönüşler tam, çok eksenli dönüşler yaklaşık izlenir.

## Ses
Nesne seçip Özellikler panelindeki "Ses" bölümünden bir `.wav` dosyası atayın (8/16/24/32 bit, mono veya stereo). "Play'de başlat" işaretliyse Play'e basınca çalar. Betikten: `audio.Play(obj)` ve `audio.Stop(obj)`. Ses dosyası projenin `assets/` klasörüne kopyalanır. Ses cihazı yoksa uygulama sessiz çalışır.

## Işık ve kamera
Sağ paneldeki "Işık ve kamera" bölümünden ışığın yeri ve rengi, arka plan rengi ve görüş açısı değiştirilir. Gölgeler de buradan açılıp kapatılır ve yumuşaklığı ayarlanır. Bu ayarlar projeyle birlikte kaydedilir.

## Sorun giderme
- `System.Windows.Forms` hataları: klasörde eski sürümden kalan dosyalar vardır. Zip'i yeni, boş bir klasöre açın.
- Uygulama açılmıyorsa kullanıcı klasörünüzdeki `vrko_hata.txt` dosyasına bakın.

## Projeler
- Ctrl+S ile kaydedilir. Proje klasöründe `project.vrko` ve `assets/` bulunur.
- Klasörün tamamını taşıyarak projeyi başka bir bilgisayarda açabilirsiniz.
- Projeler Python kodu içerir ve Play modunda çalıştırır. Yalnızca güvendiğiniz projeleri açın.

## Lisans
MIT. Ayrıntılar için `LICENSE` dosyasına bakın.

## Arayüz ve yeni araçlar (v12)
- Yeni koyu mor/camgöbeği tema, degradeli özel butonlar, çizilmiş Play / Duraklat / Tek adım simgeleri.
- **Duraklat** ve **Tek adım**: Play sırasında sahneyi dondurup kare kare ilerletir. **Hız** kaydırıcısı zamanı yavaşlatır/hızlandırır (0.1x-3x).
- **Izgara yakalama**: açıkken gizmo ile taşıma/döndürme/boyutlandırma bırakıldığında değerler 0.5 birim / 15° / 0.25 adıma oturur.
- **Uçan kamera:** sağ tık basılıyken W/A/S/D ileri-geri-yan, Q/E aşağı-yukarı, Shift hızlı.
- **Çarpışma olayı:** betikte `def on_collision(obj, other):` tanımlayın; temas başlayınca bir kez çağrılır. **Tetikleyici** işaretli nesne itmez, yalnızca olay üretir (Unity'de `isTrigger`).
