<<<<<<< HEAD
#  VRKO 3D Engine

C# ve Windows Forms altyapısıyla geliştirilmiş, OpenGL tabanlı render sistemine, yerleşik fizik motoruna ve Python betik desteğine sahip modüler bir 3D oyun motoru ve editör uygulamasıdır.

##  Önemli Özellikler

* **Görsel Düzenleyici (`EditorForm`): Windows Forms tabanlı, sahne hiyerarşisini ve nesne özelliklerini yönetmenizi sağlayan kullanıcı dostu editör arayüzü[cite: 4].
* **OpenGL Görünüm Alanı (`OpenGLViewport` & `Shader`): Gerçek zamanlı 3D sahne render etme, shader yönetimi ve grafik pipeline altyapısı[cite: 4].
* **Özel Fizik Motoru (`PhysicsEngine`): Nesneler arası çarpışma tespiti ve temel fizik simülasyonları[cite: 4].
* **Python Betikleme Desteği (`PythonScripting`): Motor içinde Python betikleri çalıştırarak oyun mantığını ve davranışları özelleştirme imkanı[cite: 4].
* **Varlık ve Mesh Yönetimi (`MeshData` & `SceneObject`): 3D model verilerinin işlenmesi, geometri yükleme ve sahne nesnelerinin hiyerarşik yönetimi[cite: 4].

##  Gereksinimler

Projeyi kendi bilgisayarınızda açmak ve derlemek için:
* Visual Studio (veya uyumlu bir C# / .NET IDE'si)
* .NET Framework / .NET Core desteği
* OpenGL uyumlu grafik sürücüsü

##  Kurulum ve Çalıştırma

1. Proje dosyalarını bilgisayarınıza indirin ve bir klasöre çıkartın.
2. `VRKO_3D_ENGINE.csproj` dosyasına çift tıklayarak veya Visual Studio ile projeyi açın[cite: 4].
3. Çözüm penceresinde (Solution Explorer) projenin ana giriş noktası olan `Program.cs` ve ana formları inceleyebilirsiniz[cite: 4].
4. Visual Studio üzerinden  Start (Başlat)  butonuna basarak editörü ve 3D motor arayüzünü çalıştırabilirsiniz.

##  Proje Mimarisi

* `EngineCore/` - Motorun çekirdek alt sistemlerini barındırır:
  * `OpenGLViewport.cs`: 3D grafik penceresi ve OpenGL çizim döngüsü[cite: 4].
  * `PhysicsEngine.cs`: Fizik ve çarpışma hesaplamaları[cite: 4].
  * `PythonScripting.cs`: Python entegrasyonu[cite: 4].
  * `Shader.cs`: GLSL/Shader yükleme ve yönetimi[cite: 4].
  * `MeshData.cs` & `SceneObject.cs`: Geometri ve sahne nesnesi yapıları[cite: 4].
* `EditorForm.cs` & `Form1.cs` - Kullanıcı arayüzü ve editör pencereleri[cite: 4].

##  Lisans

=======
#  VRKO 3D Engine

C# ve Windows Forms altyapısıyla geliştirilmiş, OpenGL tabanlı render sistemine, yerleşik fizik motoruna ve Python betik desteğine sahip modüler bir 3D oyun motoru ve editör uygulamasıdır.

##  Önemli Özellikler

* **Görsel Düzenleyici (`EditorForm`): Windows Forms tabanlı, sahne hiyerarşisini ve nesne özelliklerini yönetmenizi sağlayan kullanıcı dostu editör arayüzü[cite: 4].
* **OpenGL Görünüm Alanı (`OpenGLViewport` & `Shader`): Gerçek zamanlı 3D sahne render etme, shader yönetimi ve grafik pipeline altyapısı[cite: 4].
* **Özel Fizik Motoru (`PhysicsEngine`): Nesneler arası çarpışma tespiti ve temel fizik simülasyonları[cite: 4].
* **Python Betikleme Desteği (`PythonScripting`): Motor içinde Python betikleri çalıştırarak oyun mantığını ve davranışları özelleştirme imkanı[cite: 4].
* **Varlık ve Mesh Yönetimi (`MeshData` & `SceneObject`): 3D model verilerinin işlenmesi, geometri yükleme ve sahne nesnelerinin hiyerarşik yönetimi[cite: 4].

##  Gereksinimler

Projeyi kendi bilgisayarınızda açmak ve derlemek için:
* Visual Studio (veya uyumlu bir C# / .NET IDE'si)
* .NET Framework / .NET Core desteği
* OpenGL uyumlu grafik sürücüsü

##  Kurulum ve Çalıştırma

1. Proje dosyalarını bilgisayarınıza indirin ve bir klasöre çıkartın.
2. `VRKO_3D_ENGINE.csproj` dosyasına çift tıklayarak veya Visual Studio ile projeyi açın[cite: 4].
3. Çözüm penceresinde (Solution Explorer) projenin ana giriş noktası olan `Program.cs` ve ana formları inceleyebilirsiniz[cite: 4].
4. Visual Studio üzerinden  Start (Başlat)  butonuna basarak editörü ve 3D motor arayüzünü çalıştırabilirsiniz.

##  Proje Mimarisi

* `EngineCore/` - Motorun çekirdek alt sistemlerini barındırır:
  * `OpenGLViewport.cs`: 3D grafik penceresi ve OpenGL çizim döngüsü[cite: 4].
  * `PhysicsEngine.cs`: Fizik ve çarpışma hesaplamaları[cite: 4].
  * `PythonScripting.cs`: Python entegrasyonu[cite: 4].
  * `Shader.cs`: GLSL/Shader yükleme ve yönetimi[cite: 4].
  * `MeshData.cs` & `SceneObject.cs`: Geometri ve sahne nesnesi yapıları[cite: 4].
* `EditorForm.cs` & `Form1.cs` - Kullanıcı arayüzü ve editör pencereleri[cite: 4].

##  Lisans

>>>>>>> 18360c2 (VRKO 3D Engine ilk commit)
Bu proje açık kaynaklı geliştirme amacıyla hazırlanmıştır. Dilediğiniz gibi inceleyebilir ve geliştirebilirsiniz.