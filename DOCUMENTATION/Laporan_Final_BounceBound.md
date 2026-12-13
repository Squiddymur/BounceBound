# LAPORAN FINAL PROJECT — GENERATIVE AI-ASSISTED GAME DEVELOPMENT

**Mata Kuliah:** Workshop Kecerdasan Buatan Generatif untuk Game  
**Nama Game:** BOUNCE BOUND  
**Identitas:** `[Isi Nama Mahasiswa]` | `[Isi NRP]` / `3 D4 GT A` | `2026/2027`

---

## IDENTITAS PROJECT

| Atribut | Keterangan |
| :--- | :--- |
| **Judul Game** | Bounce Bound |
| **Nama / Tim** | `[Isi Nama Mahasiswa]` |
| **NRP / Kelas** | `[Isi NRP]` / `3 D4 GT A` |
| **Genre** | 2D Precision Action-Platformer |
| **Format** | 2D Side-Scrolling |
| **Game Engine** | Unity `6000.3.12f1` (Unity 6.3 LTS) — Universal Render Pipeline (URP 2D) |
| **Target Platform** | PC (Windows x86_64 — Direct3D 11) |
| **AI Tools** | Gemini, ChatGPT, Antigravity (AI Agent + Built-in Unity Customization) |

---

## BAB I — GAME CONCEPT

### 1.1 Deskripsi Game
**Bounce Bound** adalah game *2D Precision Action-Platformer* bergaya visual *minimalist matte flat color* yang memadukan kelincahan pergerakan udara presisi terinspirasi *Celeste* dengan mekanik tebasan pantul vertikal (*downward pogo slash*) terinspirasi *Hollow Knight*. Pemain mengendalikan seorang pendekar berpedang bersyal emas yang harus menaklukkan reruntuhan pegunungan kristal berbahaya—mulai dari padang terbuka, jembatan reruntuhan, jurang kristal berduri, hingga pendakian menara vertikal menuju *Monolith Goal Portal*. Estetika game sengaja menghindari efek kilau metalik atau *bloom* berlebihan, mengutamakan siluet tajam dan keterbacaan visual (*visual clarity*) di kecepatan tinggi.

### 1.2 Target Player
- **Target Audiens:** Pemain PC penggemar genre *indie precision platformer* dan *action-platformer* (seperti *Celeste*, *Hollow Knight*, dan *Dead Cells*) yang menyukai tantangan ketangkasan mekanik, kombo pergerakan udara, dan penguasaan ritme kontrol.
- **Intended Experience:** Menghadirkan *flow state* melalui kontrol yang sangat responsif (*snappy acceleration*, *coyote time*, *jump buffer*), umpan balik instan (*hit-stop*, *screen shake*, partikel pecahan kristal), serta siklus coba-ulang cepat (*fast retry*) di titik *Checkpoint* tanpa layar *loading* panjang ketika pemain gagal.

### 1.3 Core Gameplay
Seluruh mekanik inti dibangun secara deterministik di atas `Rigidbody2D` (`baseGravityScale = 4.0`, $g = 39.24\text{ unit/detik}^2$):
1. **Walk / Run:** Pergerakan horizontal responsif (`moveSpeed = 9.0`, `acceleration = 65.0`, `friction = 45.0`) agar karakter berhenti dan berbalik arah tanpa terasa licin.
2. **Variable Jump, Coyote Time, & Jump Buffer:** Lompatan dasar (`jumpForce = 16.5`, tinggi maks `~3.47 unit`) yang tingginya bervariasi sesuai durasi tekan tombol (`jumpCutMultiplier = 0.5`), dilengkapi toleransi tepi platform `0.12s` (*coyote time*) dan antrean input `0.12s` (*jump buffer*).
3. **Double Jump (1x Air Jump):** Lompatan kedua di udara (`doubleJumpForce = 15.5`, total jangkauan vertikal `~6.53 unit`) untuk menjangkau tebing tinggi atau mengoreksi jalur lompatan.
4. **Dash & Mid-Air Dash (Horizontal & Downward):** *Dash* berkecepatan tinggi (`dashSpeed = 24.0` selama `0.15s` tanpa gravitasi) ke arah horizontal maupun bawah/diagonal bawah. *Upward Dash* sengaja ditiadakan agar tantangan kenaikan vertikal berfokus pada *Double Jump* dan *Pogo*.
5. **Normal Horizontal Sword Slash:** Serangan tebasan pedang ke depan (`baseDamage = 1`, *cooldown* `0.22s`) untuk menghadapi musuh di darat maupun udara.
6. **Downward Pogo Slash:** Tebasan pedang ke arah bawah saat di udara (`S` / `Down` + `Attack`) yang memantulkan pemain ke atas (`pogoImpulseForce = 17.0`, tinggi pantul `~3.68 unit`) saat mengenai *Pogo Shard* atau musuh, sekaligus **me-reset kuota Air Dash dan Double Jump** secara instan untuk merangkai kombo udara (*air-chaining*).
7. **Down-Dash + Pogo Combo (*Super Pogo & Critical Strike*):** Melakukan *Downward Dash* diikuti *Pogo Slash* dalam jendela `0.40s` melipatgandakan tinggi pantulan vertikal menjadi **2x lipat** (`~7.36 unit`, kecepatan pantul $17.0 \times \sqrt{2}$) untuk melewati gerbang tinggi, serta menghasilkan **2x Critical Damage** (`2 damage` + *hit-stop* `0.07s` + kilatan emas) saat menghantam musuh.

### 1.4 Core Loop

`[TEMPAT GAMBAR 1: Diagram Core Loop Game]`

```mermaid
flowchart LR
    A["Observasi Rintangan & Pola Musuh"] --> B["Eksekusi Lompat, Air-Dash, & Pogo Slash"]
    B --> C{"Berhasil Melewati Zona?"}
    C -- "Ya (Reset Kuota Udara)" --> D["Capai Checkpoint (Pulih 5/5 HP) / Area Baru"]
    C -- "Gagal / HP Habis" --> E["Fast Respawn di Checkpoint Terakhir (Reset Dunia)"]
    E --> A
    D --> F["Taklukkan Puncak & Sentuh Monolith Portal (Victory)"]
```

**Penjelasan Alur Singkat:**  
Pemain mengamati susunan platform, duri *hazard*, posisi *Pogo Shard*, serta pergerakan musuh $\rightarrow$ mengeksekusi rangkaian lompatan, *dash*, serang pedang, dan *Pogo* (yang me-*reset* kuota gerak udara setiap mengenai target) $\rightarrow$ mencapai *Checkpoint* antar-area untuk menyimpan progres dan memulihkan HP penuh (`5/5`), atau mengalami *fast respawn* ke *Checkpoint* terakhir bila HP habis $\rightarrow$ hingga akhirnya mendaki puncak menara dan menyentuh *Monolith Goal Portal*.

### 1.5 Character & Environment

| Kategori | Nama Elemen | Deskripsi Visual & Fungsi Gameplay |
| :--- | :--- | :--- |
| **Character** | **Player (The Duelist)** | Pendekar siluet gelap berompi rapi dengan syal emas dan pedang tipis (*rapier/saber*) berjejak sabetan *cyan*. Memiliki 8 state animasi *sprite sheet* (`Idle`, `Run`, `Dash`, `Jump`, `DoubleJump`, `Fall/Landing`, `Pogo`, `Attack`). |
| **Character** | **Ground Charger (*Armored Beetle*)** | Kumbang lapis baja obsidian dengan aksen *rose-pink* (`#EC4899`). Berpatroli di atas platform tanpa jatuh (*ledge & wall check*), melakukan *wind-up* `0.35s`, lalu menerjang cepat (*charge*) ke arah pemain. |
| **Character** | **Ground Shooter (*Hooded Crystal*)** | Sosok berjubah batu gelap dengan inti kristal ungu (`#A855F7`) dan energi mulut oranye (`#FB923C`). Menjaga jarak aman di platform dan menembakkan proyektil lurus tiap `1.8s`. |
| **Character** | **Air Swooper (*Aerial Predator*)** | Burung pemangsa hitam bermata & bercakar *amber* (`#F59E0B`). Terbang pola angka-8 di area terbatas (`maxRoamRadius`), mengejar pemain, dan menukik tajam (*swoop*). |
| **Environment** | **4 Area Progresif & Parallax Pegunungan Kristal** | Latar belakang *parallax* 2 lapis (pegunungan berkabut di kejauhan & tebing kristal di depan) yang mengiringi 4 area: *Area 1 Open Field*, *Area 2 Shattered Ruins*, *Area 3 Crystal Chasm*, dan *Area 4 Spire Ascent* (ditambah arena latihan khusus di `Tutorial_Level`). |
| **Gameplay Object** | **Pogo Shard (*Winged Crystal Orb*)** | Bola kristal bersayap berinti *cyan* (animasi *idle* 6 frame). Hancur berkeping-keping sambil memantulkan pemain jika terkena *Pogo Slash*, namun melukai `1 HP` + *knockback* jika ditabrak badan secara langsung tanpa *Pogo*. |
| **Gameplay Object** | **Checkpoint, Spikes Hazard, & Monolith Portal** | Pilar *Checkpoint* penyimpan titik *respawn* & pemulih `5/5` HP, lantai duri merah (`#EF4444`) pemberi *damage/knockback*, serta portal emas *Monolith* pemicu layar kemenangan. |

`[TEMPAT GAMBAR 2: Character / Environment]`

---

## BAB II — PEMANFAATAN GENERATIVE AI

### 2.1 AI yang Digunakan

| Bidang Pengembangan | Tool / Platform | Peran & Pemanfaatan Spesifik |
| :--- | :--- | :--- |
| **Game Design** | **Gemini** | *Game ideation*, penyusunan struktur progresi 4 area level & 4 zona tutorial, serta perancangan formula parameter *game feel* (*coyote time*, *jump cut*, rasio pantulan *2x Super Pogo*). |
| **Visual / 2D / 3D** | **Gemini, ChatGPT, & Figma *(Manual)*** | **Gemini** men-generate mayoritas *sprite sheet* karakter utama, ketiga tipe musuh, *Pogo Shard*, serta aset UI *matte flat vector* (logo, tombol, panel, ikon). **ChatGPT** digunakan untuk eksplorasi dan *generate* aset gambar pendukung. **Figma** digunakan secara manual oleh developer untuk *background removal* dan merapikan *cutout* ke PNG transparan. |
| **Programming** | **Antigravity (AI Agent)** | Menulis 100% kode C# secara modular: sistem *controller* fisika 2D, animator *sprite* berbasis C#, sistem kombat & 3 AI musuh, *5-bar health* & transisi *respawn*, sistem UI *Main Menu / Tutorial Modal / Pause / Victory*, serta skrip *auto-slicer* & *scene builder* Editor. |
| **Audio** | **Antigravity (AI Agent)** | Membangun synthesizer audio prosedural berbasis gelombang matematika C# (`GameJuice.CreateProceduralTone` untuk 8 efek suara SFX dan `AmbientBgmController` untuk *looping harmonic pad & crystal arpeggio* BGM). |
| **Debugging / Testing** | **Antigravity + Developer *(Manual QA)*** | Mendiagnosis *crash log* `Editor.log` (mitigasi *swapchain crash* Direct3D 12 ke Direct3D 11), memperbaiki *bug* duplikasi komponen dan *hitbox* *down-dash*, memvalidasi kompilasi `dotnet build` (`0 Error`), serta audit optimasi tekstur & *Build Settings*. |

### 2.2 Contoh Prompt dan Output

| No | Target Aset / Sistem | Tool | Ringkasan Prompt Nyata | Output yang Dihasilkan | Keputusan |
| :-: | :--- | :--- | :--- | :--- | :---: |
| 1 | **Sprite Sheet Attack Player & Pogo Shard** | Gemini | *2D game sprite sheet of the dark-silhouette duelist character with golden scarf performing a 3-frame horizontal rapier slash with cyan crescent arc, facing right on white background* (+ 6-frame winged dark-crystal orb untuk *Pogo Shard*). | `Player_Attack.png` (`1024x571`, 3 frame) & `PogoShard_Idle.png` (`1024x764`, 6 frame). | **Direvisi** *(Dibersihkan overlap 2px ujung pedang & dihapus background di Figma lalu Dipakai)* |
| 2 | **Sprite Sheet 3 Tipe Musuh** | Gemini | *2D game sprite sheet of stylized dark-obsidian rose-pink armored beetle / hooded violet-orange crystal spitter / dark charcoal winged aerial predator, strictly facing RIGHT in 3 rows (4 Patrol, 2 WindUp, 3 Action) on solid white background.* | `Enemy_GroundCharger.png`, `Enemy_GroundShooter.png`, dan `Enemy_AirSwooper.png` (masing-masing 9 frame, `1024x764`). | **Dipakai** *(Setelah cutout transparan di Figma & pemisahan titik potong X=656 pada frame debu Charger)* |
| 3 | **Logo & Aset UI Iterasi Awal (Metalik/Glow)** | Gemini | *2D indie action-platformer title logo reading "BOUNCE BOUND" in sharp beveled metallic silver and obsidian letters with glowing #00F0FF electric cyan slash...* | Logo & konsep UI dengan efek *bevel* mengilap dan pantulan cahaya neon. | **Ditolak / Direvisi** *(Terlalu mengilap & berbeda dari art style game yang matte flat color)* |
| 4 | **Logo & Aset UI Iterasi Kedua (Matte Flat Minimalist)** | Gemini | *Minimalist flat-color 2D indie game title logo reading "BOUNCE BOUND" & blank flat geometric UI button plates / pause window frame, pure matte flat vector art style with zero glow, zero gradients, zero metallic shine.* | `BounceBound_Logo.png`, `UI_Buttons.png` (4 varian pelat), `UI_PausePanel.png`, dan `UI_PauseIcon.png` yang serasi penuh dengan gaya visual game. | **Dipakai** |
| 5 | **Sistem Gameplay, Animator C#, & Tutorial Level** | Antigravity | Instruksi terstruktur pembuatan `PlayerSpriteAnimator.cs` (aturan *conditional Frame 4* pada *Pogo* & *landing*), perluasan 4 area `Level_01_Main`, 3 AI musuh berbatas platform/*roam radius*, serta scene `Tutorial_Level` 4 zona. | 20 skrip runtime C# + 6 skrip Editor, konfigurasi prefab/scene otomatis, kompilasi `0 Warning, 0 Error`, dan ekspor `Bounce Bound.exe`. | **Dipakai** |

`[TEMPAT GAMBAR 3: Contoh hasil Generative AI]`

### 2.3 Human-in-the-Loop
Meskipun Generative AI mempercepat produksi kode dan aset visual secara signifikan, kendali kreatif dan penjaminan mutu (*Quality Assurance*) tetap dipegang secara manual oleh mahasiswa pada titik-titik krusial berikut:
1. **Kurasi & Penentuan Kesesuaian Aset Visual:** Mahasiswa menyeleksi setiap hasil *image generation* dari Gemini dan ChatGPT—memeriksa apakah proporsi tubuh karakter, arah hadap kanan, bentuk pedang, hingga konsistensi warna telah sesuai. Ketika desain logo dan UI iterasi pertama terlihat terlalu mengilap (*glossy/metallic*) dan bertabrakan dengan tema *flat color* game, mahasiswa secara manual menolak hasil tersebut dan mengarahkan ulang *prompt* ke gaya *matte flat minimalist*.
2. **Pemrosesan Manual & *Background Removal* di Figma:** Karena model AI gambar menghasilkan latar belakang putih padat atau menyisakan *fringe* piksel di tepi objek, mahasiswa mengimpor setiap lembar *sprite sheet* dan elemen UI ke **Figma** secara manual untuk menghapus latar belakang (*background removal*), merapikan *cutout* tiap pose, dan mengekspornya kembali sebagai PNG transparan (`RGBA`) siap pakai.
3. **Pengecekan Langsung & *Playtesting* di Unity Editor:** Mahasiswa menjalankan pengujian berulang di dalam Unity untuk mengevaluasi *game feel* dan menemukan celah teknis yang tidak terlihat hanya dari pembacaan kode, di antaranya:
   - Memutuskan mempertahankan ukuran karakter yang lebih ringkas (`~1.05 unit`) karena terasa lebih lincah dan cepat saat dimainkan, lalu meminta penyesuaian proporsi pada ukuran *Pogo Shard* saja.
   - Menemukan *bug* *frame drop*, platform yang sempat mengecil akibat ketidaksesuaian PPU, kegagalan pantul *Down-Dash Pogo* pada *shard* (akibat komponen ganda), *bug* memantul otomatis saat *down-dash* tanpa menekan tombol *Attack*, *crash* Editor saat *Stop $\rightarrow$ Play* di Direct3D 12, hingga teks font yang buram akibat *anti-aliasing*.
   - Setiap temuan di Unity tersebut dievaluasi secara manual oleh mahasiswa lalu diterjemahkan menjadi instruksi perbaikan presisi kepada Antigravity hingga seluruh mekanik berjalan mulus.

---

## BAB III — AI AGENT & TECHNICAL ARCHITECTURE

### 3.1 Arsitektur

`[TEMPAT GAMBAR 4: Diagram Arsitektur (AI Model -> AI Agent -> Built-in Customization/Tools -> Unity Project -> Unity Engine)]`

```mermaid
flowchart LR
    DEV["Developer (Human-in-the-Loop)\nIdeasi, Kurasi Figma, & Playtest QA"] --> MOD["AI Model\n(Gemini / ChatGPT / LLM Agent)"]
    MOD <--> AGY["AI Agent: Antigravity"]
    AGY --> CUST["Built-in Antigravity Customization & Tools\n(Direct File R/W, Unity Skills, CLI dotnet/Unity batchmode)"]
    CUST --> PROJ["Unity Project Workspace\n(Assets/Scripts, Scenes, Prefabs, Sprites, ProjectSettings)"]
    PROJ --> ENG["Unity Engine 6000.3.12f1 (URP 2D, DX11)\nPlaymode Verification & Standalone Build (.exe)"]
    ENG -->|"Feedback Visual & Temuan Bug"| DEV
```

**Hubungan Antar-Komponen Script di Dalam Proyek:**
- **Pusat Kendali Pemain:** `PlayerController2D` membaca input *New Input System* di `Update()` dan menjalankan fisika deterministik di `FixedUpdate()`. Komponen ini mengirim state pergerakan ke `PlayerSpriteAnimator` (pengendali `SpriteRenderer` langsung tanpa *Animator Controller* berat), mendelegasikan serangan ke `PlayerCombat`, serta memicu efek getar kamera pada `CameraFollow2D`.
- **Interaksi Kombat & Objek Dunia:** `PlayerCombat` dan detektor `OverlapBox` pada `PlayerController2D` berinteraksi dengan `PogoShard` (`PogoTarget`) serta kelas induk `EnemyBase` (`GroundChargerEnemy`, `GroundShooterEnemy` + `EnemyProjectile`, dan `AirSwooperEnemy` yang dianimasikan oleh `EnemySpriteAnimator`).
- **Kesehatan, Respawn, & UI:** Sentuhan bahaya memanggil `PlayerHealth.TakeDamage()`, yang memperbarui segmen bar pada `HealthUI` dan menjalankan *coroutine* kematian $\rightarrow$ memanggil `PogoShard.RestoreAllShardsInScene()` dan `EnemyBase.RespawnAllEnemiesInScene()` $\rightarrow$ menghidupkan pemain di `Checkpoint` aktif terakhir. Menyentuh `Checkpoint` bertanda `isGoalPortal` menampilkan panel tamat di `HealthUI`, sementara `MainMenuController` dan `PauseMenuController` mengatur alur perpindahan antar-scene dan *Master Volume*.
- **Presentasi Visual & Audio:** `ParallaxLayer` menggeser latar pegunungan & kristal mengikuti kamera di `LateUpdate()`, `GameJuice` mengelola *hit-stop*, *pooled particle system*, serta sintesis SFX prosedural, dan `AmbientBgmController` memutar musik latar *ambient pad* secara *looping*.

### 3.2 AI Agent

| Komponen | Detail Spesifikasi pada Proyek Bounce Bound |
| :--- | :--- |
| **Agent / Tool** | **Antigravity** (Agentic AI Coding & Unity Development Assistant) |
| **Model** | Large Language & Multimodal Reasoning Model pada platform Google DeepMind Antigravity |
| **Fungsi Agent** | Merancang arsitektur C# modular, menganalisis dimensi piksel *sprite sheet* PNG, memotong *sprite* otomatis via API Editor, merakit *prefab* & tata letak level multi-scene, mengaudit performa/aset, men-debug *crash log* Editor, serta mengekspor *Standalone Build*. |
| **Input** | Spesifikasi mekanik dari mahasiswa, file PNG hasil kurasi Figma, file font `.otf`, tangkapan layar (*screenshot*) kendala visual di Editor, serta log kompilasi/Editor Unity. |
| **Output** | 20 skrip runtime C# (`Assets/Scripts/`), 6 skrip otomatisasi Editor (`Assets/Editor/`), 3 scene aktif (`MainMenu`, `Tutorial_Level`, `Level_01_Main`), 6 prefab siap pakai, pengaturan `ProjectSettings`, laporan audit teknis, dan *playable build* `Bounce Bound.exe`. |

### 3.3 Customization / Koneksi ke Unity (Pengganti MCP)
Proyek **Bounce Bound tidak menggunakan MCP (*Model Context Protocol*) Server eksternal**. Sebagai gantinya, **Antigravity terhubung langsung ke proyek Unity melalui sistem *Customization* dan perkakas bawaan (*Built-in Tools & Domain Skills*) milik Antigravity** yang beroperasi langsung di atas direktori *workspace* proyek Unity:
1. **Direct Workspace File System Integration (`read_file`, `write_file`, `edit_file`):** Antigravity membaca dan memodifikasi skrip C# (`.cs`), konfigurasi *importer* aset (`.meta`), pengaturan proyek (`ProjectSettings.asset`, `EditorBuildSettings.asset`, `TagManager.asset`), serta skrip pembangun scene/prefab secara langsung tanpa memerlukan jembatan *socket* MCP.
2. **Built-in Unity Domain Customizations (*Skills*):** Antigravity memanfaatkan modul pengetahuan khusus Unity yang terpasang di lingkungannya (seperti `sprite-editor`, `create-2d-physics`, `ui-ugui`, dan `unity-cli`) sehingga pemotongan *sprite sheet* mematuhi standar resmi Unity 6 (`ISpriteEditorDataProvider` + `ISpriteFrameEditCapability` + `ISpriteNameFileIdDataProvider`).
3. **Command-Line Verification & Batch Automation (`run_command`):** Antigravity mengeksekusi skrip analitik piksel (.NET `System.Drawing`) untuk mengukur koordinat *bounding box* setiap *frame* animasi secara presisi sebelum dipotong, menjalankan `dotnet build` untuk menjamin `0 Error` pada setiap iterasi, serta memanggil `Unity.exe -batchmode -executeMethod` untuk meregenerasi scene dan mengekspor build Windows `x86_64`.

### 3.4 Hubungan dengan Game Engine
Alur kerja sinkronisasi antara Antigravity dan **Unity Engine `6000.3.12f1`** berlangsung dalam siklus tertutup yang aman dari korupsi serialisasi:
1. **Penulisan Skrip & Editor Builder:** Alih-alih mengedit ribuan baris YAML `.unity` secara manual yang rawan salah referensi `fileID`, Antigravity menulis logika runtime di `Assets/Scripts/` dan skrip konstruktor otomatis `[InitializeOnLoad]` di `Assets/Editor/PrototypeSetup/BounceboundPrototypeBuilder.cs` serta `PlayerSpriteSheetSlicer.cs`.
2. **Validasi Kompilasi Instan:** Setiap selesai mengubah kode, Antigravity menjalankan `dotnet build "Assembly-CSharp.csproj"` dan `dotnet build "Assembly-CSharp-Editor.csproj"` untuk memastikan `0 Warning(s), 0 Error(s)` sebelum kode disentuh oleh Unity Editor.
3. **Rekonstruksi Otomatis oleh Unity Engine:** Saat Unity Editor difokuskan (atau dijalankan lewat *batchmode*), Unity mendeteksi kenaikan *version stamp* pada `BounceboundPrototypeStamp.txt`, memotong *sprite sheet*, memperbarui seluruh *prefab*, merakit ulang hierarki scene `MainMenu.unity`, `Tutorial_Level.unity`, dan `Level_01_Main.unity` menggunakan API resmi `EditorSceneManager` dan `PrefabUtility`, lalu menyimpannya ke disk.
4. **Pengujian Playmode oleh Mahasiswa:** Mahasiswa menekan *Play* di Unity Editor untuk menguji langsung rasa kendali, fisika, UI, dan audio, lalu memberikan umpan balik untuk iterasi berikutnya.

---

## BAB IV — IMPLEMENTASI GAME

### 4.1 Implementasi Gameplay
Implementasi permainan disusun dalam alur lengkap dari pembukaan, pelatihan opsional, tantangan utama 4 area, hingga penyelesaian akhir:
1. **Main Menu & Popup Konfirmasi Tutorial (`MainMenu.unity`):** Menampilkan logo *flat minimalist* **Bounce Bound** di atas latar *parallax* pegunungan kristal dengan musik *ambient pad* lembut. Menekan **PLAY** memunculkan jendela modal konfirmasi `"Do you want to start tutorial?"`: memilih **YES** membawa pemain ke `Tutorial_Level`, sedangkan **NO** langsung memulai `Level_01_Main`. Tersedia pula menu **SETTINGS** (pengatur *Master Volume* `0%–100%` yang tersimpan permanen di `PlayerPrefs`) dan **QUIT**.
2. **Level Tutorial Terkalibrasi Fisika (`Tutorial_Level.unity`):** Dirancang dalam 4 zona bertahap sesuai perhitungan jangkauan lompatan & *dash* karakter:
   - *Zona 1 (Movement, Jump, & Double Jump):* Latihan lompat bertingkat (`+2.4u`) dan tebing tinggi (`+5.3u`, celah `6.5u`) dengan lantai pengaman tanpa duri di bawahnya.
   - *Zona 2 (Dash & Mid-Air Dash):* Dilengkapi *Checkpoint 1*, jurang lebar `9.2u`, dan platform melayang sejauh `10.0u` (`+1.4u`) yang mewajibkan kombinasi `Jump -> Mid-Air Dash` di atas duri.
   - *Zona 3 (Combat & Pogo):* Dilengkapi *Checkpoint 2*, arena kombat pedang melawan `GroundChargerEnemy`, rantai 2 `PogoShard` (*auto-respawn* `2.2s` khusus tutorial agar pemula bebas berlatih), serta sub-zona latihan kombo *Down-Dash + Pogo (2x Damage & 2x Super Bounce)* melawan `GroundChargerEnemy` dan `AirSwooperEnemy` (`maxRoamRadius = 4.0`).
   - *Zona 4 (Completion):* Menyentuh `Tutorial_Goal_Portal` menampilkan layar **`TUTORIAL COMPLETE`** dengan tombol **START GAME** (langsung menuju `Level_01_Main`) dan **MAIN MENU**.
3. **Level Utama 4 Area Progresif (`Level_01_Main.unity`):** Berdurasi 5–10 menit melintasi `x = -16` hingga `x = +285` dan ketinggian `y = +48.5`:
   - *Area 1 — Open Field:* Dataran latihan terbuka lengkap dengan papan *World-Space Control Hint*, teras kombat ringan, dan gerbang *Super Pogo* menuju reruntuhan.
   - *Area 2 — Shattered Ruins:* Pilar-pilar berjarak di atas jurang duri dengan kombinasi pengejaran `GroundChargerEnemy`, tembakan `GroundShooterEnemy`, dan sergapan udara `AirSwooperEnemy`.
   - *Area 3 — Crystal Chasm:* Jurang kristal panjang yang menuntut rantai *Pogo* beruntun di atas *Pogo Shard* (yang langsung hancur saat dipijak) dan musuh udara tanpa menyentuh tanah.
   - *Area 4 — Spire Ascent & Goal:* Pendakian menara vertikal berlapis menggunakan *Down-Dash Super Pogo* dan *Double Jump* menuju `Monolith_Goal_Portal` yang memunculkan layar kemenangan **`LEVEL COMPLETE`** (`PLAY AGAIN` / `MAIN MENU`).
4. **Sistem 5-Bar Health, Pause Menu, & Fast Respawn:** HUD pojok kiri atas menampilkan 5 segmen kesehatan berwarna hijau zamrud (`#10B981`, berubah merah `#EF4444` saat $\le 2$ HP). Saat terkena bahaya, pemain terpental menjauh dengan *i-frames* `1.0s`. Bila HP habis, pemain pecah menjadi partikel, layar menggelap mulus, seluruh musuh dan *Pogo Shard* dipulihkan, dan pemain hidup kembali di *Checkpoint* terakhir dengan `5/5` HP. Menu **Pause** (`ESC` / `P` atau ikon kanan atas) mendukung `RESUME`, `RESTART`, dan `QUIT TO MAIN MENU`.

`[TEMPAT GAMBAR 5: Screenshot Gameplay]`

### 4.2 Implementasi Asset

| Kategori | Nama File Aset (`Assets/...`) | Format & Resolusi | Sumber Pembuatan | Implementasi di Unity |
| :--- | :--- | :--- | :--- | :--- |
| **Character (Player)** | `Player_Idle.png` (4f), `Player_Run.png` (8f), `Player_Dash.png` (4f), `Player_Jump.png` (6f), `Player_DoubleJump.png` (4f), `Player_Fall.png` (4f), `Player_Pogo.png` (4f), `Player_Attack.png` (3f) | PNG `RGBA` (`1024×571` / `1024×764`) | Gemini + *Cutout* manual di Figma | Sprite `Multiple`, `FullRect`, PPU terkalibrasi (`195–410`), dikontrol langsung oleh `PlayerSpriteAnimator.cs`. |
| **Character (Enemies)** | `Enemy_GroundCharger.png` (9f), `Enemy_GroundShooter.png` (9f), `Enemy_AirSwooper.png` (9f) | PNG `RGBA` (`1024×764`) | Gemini + *Cutout* manual di Figma | Sprite `Multiple` (4 *Patrol*, 2 *WindUp*, 3 *Action*), `PPU = 165–175`, dikontrol `EnemySpriteAnimator.cs`. |
| **Environment** | `Background_Far_Mountains.jpg`, `Background_Foreground_Crystals.png`, `SolidColor_Unit.png`, `FlatSquare_1x1.png` | JPG `RGB` & PNG `RGBA` (`1024×571`, `64×64`) | Gemini / ChatGPT + Figma + Prosedural | Sorting Layer `Background` (`Order 0 & 1`, `PPU = 96`) dengan `ParallaxLayer.cs` *mirror-wrapping*; platform memakai blok solid `Default`. |
| **Prop (Gameplay)** | `PogoShard_Idle.png` (6 frame) | PNG `RGBA` (`1024×764`) | Gemini + *Cutout* manual di Figma | Sprite `Multiple` grid `3×2` (`PPU = 165`), animasi *idle* 6 frame di `PogoShard.cs` + partikel pecahan *cyan*. |
| **UI & Font** | `BounceBound_Logo.png`, `UI_Buttons.png` (4 pelat), `UI_PausePanel.png`, `UI_PauseIcon.png`, `Runavess Demo.otf` | PNG `RGBA` & OTF Font | Gemini + Figma (`Runavess Demo` dari Lettersweet Studio) | Canvas `Pixel Perfect`, tombol `SpriteSwap` *hover cyan*, font dirender `HintedRaster` + `FilterMode.Point` agar tajam tanpa blur. |
| **Audio (SFX & BGM)** | 8 Klip SFX Prosedural + 2 Trek BGM Prosedural (`MenuCrystalPad` & `LevelCrystalPulse`) | `AudioClip` PCM Runtime (`44.1 kHz` & `22.05 kHz`) | Kode C# Antigravity (`GameJuice` & `AmbientBgmController`) | Disintesis otomatis di memori saat *boot* tanpa beban ukuran file audio eksternal, terhubung penuh ke *Master Volume*. |

### 4.3 Implementasi Game Engine
1. **Daftar Scene Aktif di `EditorBuildSettings`:**
   - `[0] Assets/Scenes/MainMenu.unity`: Layar pembuka, pengaturan suara, dan popup konfirmasi tutorial.
   - `[1] Assets/Scenes/Tutorial_Level.unity`: Arena pelatihan terkalibrasi 4 zona menuju portal mulai permainan.
   - `[2] Assets/Scenes/Level_01_Main.unity`: Level utama 4 area berdurasi penuh menuju *Monolith Goal Portal*.
2. **Prefab & GameObject Utama (`Assets/Prefabs/`):**
   - `Player.prefab`, `PogoShard.prefab`, `Checkpoint.prefab`, `GroundChargerEnemy.prefab`, `GroundShooterEnemy.prefab`, dan `AirSwooperEnemy.prefab`, ditambah manajer scene `Main Camera` (`CameraFollow2D`), `ParallaxEnvironment`, `BGM_Ambience`, `GameJuice`, dan `HUD_Canvas`.
3. **Daftar Skrip C# (`Assets/Scripts/` & `Assets/Editor/`):**
   - *Gameplay & Player (6 skrip):* `PlayerController2D.cs`, `PlayerSpriteAnimator.cs`, `PlayerCombat.cs`, `PlayerHealth.cs`, `CameraFollow2D.cs`, `Checkpoint.cs`.
   - *Interactive Props & Enemies (7 skrip):* `PogoShard.cs`, `PogoTarget.cs`, `EnemyBase.cs`, `GroundChargerEnemy.cs`, `GroundShooterEnemy.cs`, `AirSwooperEnemy.cs`, `EnemyProjectile.cs`, `EnemySpriteAnimator.cs`.
   - *Audio, VFX, & Environment (3 skrip):* `GameJuice.cs`, `AmbientBgmController.cs`, `ParallaxLayer.cs`.
   - *User Interface (3 skrip):* `MainMenuController.cs`, `PauseMenuController.cs`, `HealthUI.cs`.
   - *Editor Pipeline (6 skrip):* `BounceboundPrototypeBuilder.cs`, `PlayerSpriteSheetSlicer.cs`, `ParkourTilesetAndLevelBuilder.cs`, `CreatePaletteHelper.cs`, `SpriteSegment3x3Grid.cs`, `TilemapRuleTileCreateFromSegment.cs`.
4. **Integrasi Aset & Auto-Slicing:** Seluruh lembar *sprite sheet* dipotong secara programatik oleh `PlayerSpriteSheetSlicer.cs` menggunakan `ISpriteEditorDataProvider` dengan titik *pivot* kustom (misalnya menggeser *pivot* `Player_Attack` Frame 1 ke `(0.42, 0.48)` agar posisi badan karakter tetap stabil saat busur pedang memanjang ke depan), lalu `isReadable` dinonaktifkan (`false`) pada ke-17 tekstur untuk menghemat 50% pemakaian RAM tekstur pada *final build*.

---

## BAB V — TESTING & EVALUATION

### 5.1 Functional Testing

| Kategori Uji | Skenario Pengujian | Hasil yang Diharapkan | Status Aktual |
| :--- | :--- | :--- | :---: |
| **Movement** | *Walk/Run*, *Variable Jump*, *Coyote Time*, *Jump Buffer*, *1x Double Jump*, *Horizontal & Downward Dash*. | Kontrol responsif, *Upward Dash* nonaktif, animasi *sprite* berpindah mulus termasuk *Landing Squash* Frame 4. | **Pass** |
| **Interaction** | Tebasan *Pogo* ke `PogoShard` vs tabrakan badan langsung ke `PogoShard` tanpa *Pogo*. | *Pogo* menghancurkan *shard*, memantulkan pemain, dan me-*reset* kuota *Dash/Jump*; tabrakan badan mengurangi `1 HP` + *knockback*. | **Pass** |
| **Gameplay & Combat** | Serangan pedang biasa (`1 dmg`), kombo *Down-Dash + Pogo* (`2x dmg` & `2x bounce`), perilaku 3 AI musuh, dan *Checkpoint*. | `Charger` & `Shooter` tidak jatuh dari platform; `AirSwooper` patuh pada `maxRoamRadius`; kombo *Down-Dash* hanya memantul bila pemain menekan tombol *Attack/Pogo*. | **Pass** |
| **UI & Navigation** | *Main Menu* $\rightarrow$ Popup `"Do you want to start tutorial?"` (`YES`/`NO`), *Settings Volume*, dan *Pause Menu* (`Resume`, `Restart`, `Quit to Main Menu`). | Seluruh tombol aktif dengan efek *hover cyan*, font tajam tanpa blur, *Pause* membekukan `Time.timeScale = 0f` dan mengunci input karakter. | **Pass** |
| **Audio** | Pemutaran 8 SFX prosedural serta *looping BGM* di *Main Menu*, *Tutorial*, dan *Level 1*. | BGM berputar mulus tanpa bunyi *click* di sambungan *loop*, tidak menenggelamkan SFX, dan patuh pada *slider Master Volume*. | **Pass** |
| **Completion & Build** | Menyentuh `Tutorial_Goal_Portal` & `Monolith_Goal_Portal`, kematian `0 HP`, serta ekspor `Bounce Bound.exe`. | Panel `TUTORIAL COMPLETE` (`START GAME`) dan `LEVEL COMPLETE` (`PLAY AGAIN` / `MAIN MENU`) tampil rapi; kompilasi `0 Warning, 0 Error`; `.exe` berjalan stabil di DX11. | **Pass** |

### 5.2 Evaluasi Generative AI

| Output AI | Masalah / Kelebihan yang Ditemukan | Tindakan (`Dipakai / Direvisi / Ditolak`) |
| :--- | :--- | :---: |
| **Sprite Sheet Karakter, Pogo Shard, & 3 Musuh (Gemini)** | **Kelebihan:** Siluet pose dinamis dan palet warna konsisten. **Masalah:** Latar masih berupa warna solid, terdapat tumpang-tindih (*overlap*) `2px` ujung pedang pada `Player_Attack.png`, serta efek debu `Enemy_GroundCharger.png` Frame 8–9 hampir menyatu. | **Direvisi** *(Dihapus background di Figma, dibersihkan piksel overlap & dipisahkan titik slice di X=656, lalu Dipakai)* |
| **Logo & UI Generasi Pertama (Gemini)** | **Masalah:** Memiliki efek *bevel* metalik mengilap dan cahaya neon yang kontras dengan gaya *matte flat color* karakter dan dunia game. | **Ditolak** *(Diganti prompt baru bergaya matte flat minimalist dan hasil barunya Dipakai)* |
| **Kode Sistem Gameplay & Slicer C# (Antigravity)** | **Kelebihan:** Modular, bersih (`0 Warning, 0 Error`), dan bebas beban `AnimatorController`. **Masalah selama iterasi:** Urutan penambahan komponen dengan `[RequireComponent]` sempat membuat duplikat `PlayerController2D` pada prefab, serta *listener* tombol UI yang dipasang saat Edit Mode tidak ikut terserialisasi ke scene. | **Direvisi** *(Ditambahkan guard anti-duplikat, binding tombol dipindah ke `Awake()`, dan audit `victoryBannerPanel` diperbaiki hingga Dipakai)* |
| **Konfigurasi Default Graphics API Unity 6** | **Masalah:** Mode *Auto Graphics API* memilih Direct3D 12 yang memicu *crash* `D3D12SwapChain::Present` pada GPU laptop saat menekan *Stop $\rightarrow$ Play*. | **Direvisi** *(Dikunci ke Direct3D 11 di `ProjectSettings.asset`, masalah crash teratasi 100%)* |

### 5.3 Keterbatasan AI
1. **Konsistensi Spasial & Transparansi pada *Sprite Sheet*:** Model AI gambar belum mampu menjamin jarak antar-*grid* yang seragam secara matematis maupun *alpha channel* yang benar-benar bersih dari artefak tepi, sehingga tetap membutuhkan pembersihan *background* manual di **Figma** serta pengukuran *bounding box* piksel per *frame* beserta penyesuaian *custom pivot*.
2. **Ketidakmampuan Merasakan *Game Feel* Secara Langsung:** AI dapat menghitung rumus fisika di atas kertas, tetapi tidak bisa "merasakan" apakah ukuran karakter terasa lambat, apakah *hit-stop* terlalu lama sehingga terasa seperti *lag*, atau apakah *down-dash* yang otomatis memantul terasa seperti *bug*. Penilaian rasa bermain ini mutlak membutuhkan *playtest* manusia.
3. ** Nuansa Siklus Hidup Serialisasi Engine:** Pada pengembangan di Unity, perbedaan antara *Edit Mode* dan *Play Mode* (seperti non-persistennya `UnityEvent.AddListener` saat scene disimpan, atau atribut `[RequireComponent]` yang diam-diam menggandakan komponen saat perakitan prefab) memerlukan inspeksi log dan pengujian langsung di dalam engine.

---

## BAB VI — HKI, LISENSI & AI DISCLOSURE

### 6.1 Asset & License

| Kategori Aset | Daftar Aset | Sumber / Pembuat | Status Lisensi & Penggunaan |
| :--- | :--- | :--- | :--- |
| **Character Sprites** | 8 *sprite sheet* Player & 3 *sprite sheet* Enemy (`Assets/Sprites/Player/`, `Assets/Sprites/Enemies/`) | Dihasilkan dengan **Gemini**, dikurasi & dihapus *background* secara manual oleh mahasiswa di **Figma** | Karya turunan AI untuk keperluan akademik non-komersial mata kuliah. |
| **Environment & Prop Sprites** | `Background_Far_Mountains.jpg`, `Background_Foreground_Crystals.png`, `PogoShard_Idle.png`, `FlatSquare_1x1.png`, `SolidColor_Unit.png` | Dihasilkan dengan **Gemini** & **ChatGPT**, diedit manual di **Figma**, serta tekstur primitif prosedural | Bebas digunakan untuk proyek akademik non-komersial. |
| **UI Sprites & Custom Font** | `BounceBound_Logo.png`, `UI_Buttons.png`, `UI_PausePanel.png`, `UI_PauseIcon.png` (Gemini + Figma); Font **`Runavess Demo.otf`** | UI oleh **Gemini + Figma**; Font `Runavess Demo` oleh **Lettersweet Studio** (`Creative Fabrica`) | Font berlisensi resmi **Free for Personal / Non-Commercial Academic Use** (sesuai `Readme.txt` pembuat). |
| **Audio (SFX & BGM)** | 8 SFX Gameplay & 2 Trek Looping BGM (`AmbientBgmController.cs` & `GameJuice.cs`) | Disintesis secara matematis (prosedural PCM C#) di *runtime* | **100% Orisinal / Bebas Royalti** (tanpa sampel audio pihak ketiga). |
| **Source Code C#** | 20 skrip *runtime* (`Assets/Scripts/`) & 6 skrip *Editor* (`Assets/Editor/`) | Ditulis bersama **Antigravity (AI Agent)** di bawah arahan & verifikasi mahasiswa | Kode proyek akademik orisinal tim pengembang; pustaka engine tunduk pada lisensi **Unity Personal**. |

### 6.2 AI Disclosure
Dengan penuh kejujuran akademik, pengembang menyatakan bahwa proyek **Bounce Bound** dikembangkan melalui kolaborasi *Generative AI* dan pengerjaan manual *Human-in-the-Loop* sebagai berikut:
- **Gemini** digunakan untuk membantu ideasi konsep mekanik serta men-*generate* mayoritas aset gambar 2D (*sprite sheet* pemain, musuh, *Pogo Shard*, logo, dan elemen UI *flat color*).
- **ChatGPT** digunakan sebagai pendamping eksplorasi dan pembuatan aset visual pendukung.
- **Antigravity (AI Agent)** digunakan untuk menulis, merefaktor, mengaudit, dan men-*debug* seluruh skrip pemrograman C#, synthesizer audio prosedural, pemotong *sprite sheet* otomatis, serta skrip perakitan level di proyek Unity.
- **Kontribusi Manual Mahasiswa:** Seluruh keputusan arah desain, seleksi kelayakan hasil visual AI, proses pembersihan latar belakang (*background removal*) dan perapihan potongan gambar di **Figma**, pengujian berulang (*playtesting*) di Unity Editor, penemuan *bug* mekanik/fisika/tampilan, hingga validasi kelayakan *playable build* akhir dilakukan secara mandiri dan bertanggung jawab oleh mahasiswa.

---

## BAB VII — KESIMPULAN

### 7.1 Kesimpulan
Proyek **Bounce Bound** berhasil diwujudkan sebagai game *2D Precision Action-Platformer* utuh di Unity `6000.3.12f1` (URP 2D) yang memenuhi seluruh alur permainan dari `MainMenu` (lengkap dengan pengaturan *Master Volume* dan opsi konfirmasi tutorial), `Tutorial_Level` 4 zona yang terkalibrasi secara fisika, hingga `Level_01_Main` berdurasi 5–10 menit yang mencakup 4 area progresif, 3 tipe AI musuh unik, mekanik kombo *Down-Dash + Pogo (2x Bounce & 2x Damage)*, sistem *5-Bar Health* dengan *Checkpoint Respawn*, audio BGM/SFX prosedural, dan ekspor *Windows x86_64 Standalone Build* (`Bounce Bound.exe`) dengan status kompilasi bersih `0 Warning(s), 0 Error(s)`.

### 7.2 Evaluasi Penggunaan GenAI
- **Aspek yang Paling Terbantu oleh GenAI:** Percepatan pembuatan variasi *sprite sheet* multi-*frame* dalam waktu singkat menggunakan Gemini/ChatGPT, serta penulisan arsitektur C# kompleks, *custom sprite slicer*, audio prosedural, dan *debugging* log teknis secara cepat dan terstruktur oleh Antigravity.
- **Aspek yang Tetap Membutuhkan Intervensi Manual Tinggi:** Menjaga konsistensi *art direction* (*matte flat minimalist*), membersihkan transparansi aset secara presisi di Figma, serta menguji dan menyempurnakan *game feel* (ukuran karakter, jarak lompatan, perilaku *hitbox* kombo *pogo*, dan kenyamanan kamera) langsung melalui *playtesting* manusia di Unity.

### 7.3 Pengembangan Selanjutnya
1. **Pertarungan Boss Akhir (*Guardian of the Spire*):** Menambahkan pertarungan *boss* multi-fase di puncak Area 4 yang menguji penguasaan kombo *Down-Dash Critical Pogo* secara intensif.
2. **Visual Platform Bertekstur *RuleTile* Penuh:** Mengaplikasikan *tileset* batu kristal berpola otomatis pada seluruh platform di `Level_01_Main` dan `Tutorial_Level` serta menambahkan dekorasi latar depan (*foreground props*) dan partikel cuaca.
3. **Komposisi Musik Latar Dinamis Per Area & Dukungan Rebind Kontrol:** Menghadirkan aransemen musik yang berubah mengikuti intensitas tiap area serta menu pengaturan kustomisasi tombol *keyboard/gamepad*.

---

## DAFTAR PUSTAKA / REFERENSI

1. **Unity Technologies.** (2026). *Unity 6.3 LTS (6000.3) User Manual & Scripting API Reference (2D Physics, URP 2D, & ISpriteEditorDataProvider)*. Diakses dari https://docs.unity3d.com/6000.3/Documentation/Manual/
2. **Google.** (2026). *Gemini Multimodal & Image Generation Documentation*. Diakses dari https://ai.google.dev/
3. **OpenAI.** (2026). *ChatGPT & Image Generation Documentation*. Diakses dari https://platform.openai.com/docs/
4. **Google DeepMind.** (2026). *Antigravity Agentic IDE & Customization Guide*.
5. **Figma.** (2026). *Figma Design & Image Editing Documentation*. Diakses dari https://help.figma.com/
6. **Maddy Makes Games.** (2018). *Celeste* [Video Game] — Referensi desain *2D precision platforming*, *coyote time*, *jump buffering*, dan *fast respawn*.
7. **Team Cherry.** (2017). *Hollow Knight* [Video Game] — Referensi desain *downward slash pogo bounce* dan *air-combat spacing*.
8. **Lettersweet Studio.** *Runavess Font Family (Personal/Academic Use License)*. Diakses dari https://www.creativefabrica.com/product/runavess/

---

## LAMPIRAN

### Lampiran A — AI Production Log

| No | Tahap | Tool / Model | Ringkasan Prompt / Instruksi | Output yang Dihasilkan | Keputusan |
| :-: | :--- | :--- | :--- | :--- | :---: |
| 1 | **Ideation & Core Mechanics** | Gemini & Antigravity | Merancang mekanik *2D precision platformer* dengan *Walk, Variable Jump, Double Jump, Horizontal/Downward Dash*, dan *Downward Pogo* yang melipatgandakan pantulan setelah *Down-Dash*. | Konsep mekanik *Bounce Bound* & skrip awal `PlayerController2D.cs`, `PogoTarget.cs`, `CameraFollow2D.cs`, `GameJuice.cs`. | **Dipakai** |
| 2 | **Player Sprite Sheets (7 State Awal)** | Gemini + Figma | Generate 7 lembar *sprite sheet* pendekar bersyal emas menghadap kanan (`Idle` 4f, `Run` 8f, `Dash` 4f, `Jump` 6f, `DoubleJump` 4f, `Fall` 4f, `Pogo` 4f) di latar putih. | 7 PNG *sprite sheet* karakter; dihapus *background* di Figma & diintegrasikan ke `PlayerSpriteAnimator.cs`. | **Dipakai** |
| 3 | **Environment Parallax** | Gemini / ChatGPT + Figma | Generate ilustrasi pegunungan berkabut (`Far`) dan siluet batu kristal (`Foreground`) untuk latar *parallax* 2D. | `Background_Far_Mountains.jpg` & `Background_Foreground_Crystals.png` dengan `ParallaxLayer.cs` *mirror-wrapping*. | **Dipakai** |
| 4 | **Ekspansi Level 4 Area, Health, & 3 AI Enemy** | Antigravity | Perluas gameplay menjadi level 5–10 menit (4 area), sistem *5-Bar Health* + *Checkpoint*, perilaku baru `PogoShard`, kombo *2x Crit Pogo*, dan 3 tipe musuh (`Charger`, `Shooter`, `AirSwooper`). | `PlayerHealth.cs`, `HealthUI.cs`, `PlayerCombat.cs`, `PogoShard.cs`, `Checkpoint.cs`, `EnemyBase.cs` + 3 subkelas, dan `Level_01_Main.unity`. | **Dipakai** |
| 5 | **Player Attack & Pogo Shard Sprites** | Gemini + Figma + Antigravity | Generate 3-frame tebasan pedang horizontal pemain dan 6-frame bola kristal bersayap untuk *Pogo Shard*, lalu pasang ke sistem animasi. | `Player_Attack.png` & `PogoShard_Idle.png`; perapihan piksel *overlap* & integrasi animasi *idle* 6 frame. | **Direvisi $\rightarrow$ Dipakai** |
| 6 | **3 Enemy Sprite Sheets** | Gemini + Figma + Antigravity | Generate 3 *sprite sheet* musuh menghadap kanan dengan 3 baris state (`4 Patrol`, `2 WindUp`, `3 Action`) untuk *Beetle Charger*, *Hooded Crystal Shooter*, dan *Aerial Predator*. | `Enemy_GroundCharger.png`, `Enemy_GroundShooter.png`, `Enemy_AirSwooper.png` + `EnemySpriteAnimator.cs`. | **Direvisi $\rightarrow$ Dipakai** |
| 7 | **Debugging Crash DX12 & Hitbox Down-Dash** | Developer QA + Antigravity | Cek penyebab Unity *crash* saat *Stop $\rightarrow$ Play* dan perbaiki *bug* pemain memantul saat *down-dash* tanpa menekan *Attack*. | Diagnosis `Editor.log` (`D3D12SwapChain::Present`) $\rightarrow$ migrasi ke Direct3D 11 + perbaikan `StartDash()` di `PlayerController2D.cs`. | **Dipakai** |
| 8 | **UI & Logo (Iterasi 1 — Glossy/Metallic)** | Gemini | Generate logo `"BOUNCE BOUND"` dengan efek metalik *bevel* dan kilatan sabetan *electric cyan*. | Gambar logo bergaya mengilap/neon. | **Ditolak** *(Tidak sesuai tema flat color)* |
| 9 | **UI & Logo (Iterasi 2 — Matte Flat Minimalist)** | Gemini + Figma + Antigravity | *Tweak prompt* logo, 4 pelat tombol, panel *Pause/Settings*, dan ikon *Pause* ke gaya *matte flat color* minimalis tanpa *glow/gradien*, dipadukan dengan font `Runavess Demo.otf` tanpa *anti-aliasing*. | `BounceBound_Logo.png`, `UI_Buttons.png`, `UI_PausePanel.png`, `UI_PauseIcon.png` + `MainMenuController.cs` & `PauseMenuController.cs`. | **Dipakai** |
| 10 | **Audit Final, BGM, Victory UI, & Tutorial Level** | Antigravity | Audit proyek menyeluruh, tambahkan `VictoryBannerPanel`, `AmbientBgmController`, popup konfirmasi tutorial di *Main Menu*, scene 4 zona `Tutorial_Level.unity`, optimasi tekstur (`isReadable = false`), dan ekspor `.exe`. | `Tutorial_Level.unity`, `AmbientBgmController.cs`, proyek bersih `0 Warning, 0 Error`, dan *final build* `BUILD/playable_build/Bounce Bound.exe`. | **Dipakai** |

---

### Lampiran B — Screenshot Proses

1. **Proses Eksplorasi AI & Agentic Development:**  
   `[TEMPAT SCREENSHOT 1: Screenshot proses AI / Agent (Gemini, ChatGPT, Figma, atau percakapan/eksekusi di Antigravity)]`

2. **Proses Perakitan di Unity Engine:**  
   `[TEMPAT SCREENSHOT 2: Screenshot proses game engine ( tampilan Hierarchy, Scene View, dan Inspector pada Level_01_Main / Tutorial_Level di Unity 6.3 )]`

3. **Proses Debugging, Audit, & Pengujian:**  
   `[TEMPAT SCREENSHOT 3: Screenshot debugging / testing ( Console bersih 0 Error, pengujian hitbox Pogo, atau Build Settings )]`

4. **Tampilan Akhir Gameplay (Final Build):**  
   `[TEMPAT SCREENSHOT 4: Screenshot final gameplay ( Main Menu Bounce Bound, aksi Pogo & Combat di Level 1, serta layar Victory )]`

---

### Lampiran C — Link Project

| Deliverable | Tautan Akses |
| :--- | :--- |
| **Source Project (Unity Repository / Drive)** | `[Link Repository / Drive Source Project]` |
| **Playable Build (`BUILD/playable_build/Bounce Bound.exe`)** | `[Link Drive Playable Build (.zip)]` |
| **Video Demo Gameplay (5–10 Menit)** | `[Link YouTube / Drive Video Demo]` |
