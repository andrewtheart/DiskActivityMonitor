---
lang: id
pagetitle: Bantuan Disk Activity Monitor
---

# Panduan Bantuan Disk Activity Monitor {#disk-activity-monitor-help-guide}

Panduan ini membahas penginstalan, penggunaan sehari-hari, peringatan, diagnostik kesehatan drive, pencarian nilai TBW, antarmuka baris perintah, pemeliharaan, pemecahan masalah, dan build rilis.

Di dasbor baki, pilih tombol **?** di bagian atas untuk membuka panduan ini dalam jendela modal. Proses build mengonversi sumber Markdown ini menjadi `HELP.html` yang bergaya dan mudah dinavigasi; tautan eksternal terbuka di browser default, dan `Esc` menutup jendela modal.

Untuk detail arsitektur dan informasi bagi kontributor, lihat [README.md](README.md). Untuk catatan khusus penginstal, lihat [installer/README.md](installer/README.md).

## Daftar isi {#contents}

- [Apa yang diukur Disk Activity Monitor](#what-disk-activity-monitor-measures)
- [Instal dan mulai](#install-and-start)
- [Tur dasbor](#dashboard-tour)
- [Ketahanan SSD dan masa pakai drive terpakai](#ssd-endurance-and-drive-life-used)
- [Pencarian nilai TBW](#rated-tbw-lookup)
- [Peringatan, pengabaian, dan penundaan](#alerts-dismissal-and-snoozing)
- [Pemindaian SMART langsung](#live-smart-scan)
- [Permintaan tulis aplikasi teratas](#top-application-write-requests)
- [Aturan penangguhan otomatis](#auto-suspend-rules)
- [Bahasa](#language)
- [Referensi pengaturan](#settings-reference)
- [Panduan baris perintah](#command-line-guide)
- [File, privasi, dan pencadangan](#files-privacy-and-backup)
- [Pemecahan masalah](#troubleshooting)
- [Copot instalan dan atur ulang](#uninstall-and-reset)
- [Alur kerja pengembang dan rilis](#developer-and-release-workflows)

---

## Apa yang diukur Disk Activity Monitor {#what-disk-activity-monitor-measures}

Disk Activity Monitor menggabungkan beberapa sumber data Windows:

- **Penghitung kinerja disk fisik** menyediakan lalu lintas baca/tulis aktual yang mencapai setiap disk.
- **Peristiwa FileIO ETW kernel** mengaitkan permintaan I/O file logis dengan proses.
- **Data penyimpanan/WMI Windows** mengidentifikasi disk, jenis media, pemetaan volume, kesehatan, dan informasi keandalan.
- **Telemetri SMART/NVMe** menyediakan penulisan seumur pakai, keausan, suhu, kapasitas cadangan, kesalahan media, pematian tidak aman, dan bidang terkait bila didukung.
- **Peristiwa Disk 11 di log System Windows** mengungkap kesalahan jalur pengontrol berulang yang dapat menandakan ketidakstabilan kabel, port, daya, wadah drive, atau pengontrol.

Dua angka yang tampak mirip memiliki arti yang berbeda:

1. **Penulisan per disk** adalah lalu lintas perangkat fisik dan merupakan masukan utama untuk pelacakan ketahanan SSD.
2. **Penulisan per proses** adalah permintaan penulisan file logis yang dibuat oleh perangkat lunak. Caching, penggabungan, data yang ditimpa, dan aktivitas multi-disk dapat membuat total ini berbeda dari penulisan disk fisik.

Pengumpul menggabungkan sampel ke dalam bucket SQLite satu menit. Dasbor kemudian merangkum bucket tersebut menjadi tampilan per jam, harian, dan mingguan.

### Satuan {#units}

Setiap ukuran data dan laju transfer menggunakan satuan SI desimal, konvensi yang sama dengan kapasitas drive
dan nilai TBW pabrikan: 1 KB = 1.000 byte, 1 MB = 1.000.000 byte, 1 GB = 10^9 byte, dan
1 TB = 10^12 byte. Dengan demikian, penulisan seumur pakai dapat dibandingkan langsung dengan nilai TBW. Pengaturan
ukuran seperti ambang batas peringatan tulis, batas derau proses, batas minimum per file,
peringatan ukuran database, dan ukuran penginstal maksimum menggunakan satuan yang sama. Satu-satunya pengecualian
adalah dua batas memori pantauan langsung, yang diberi label KiB (1 KiB = 1.024 byte).

Versi sebelum 1.4.18 menampilkan besaran biner dengan label desimal, sehingga penulisan seumur pakai yang sama
tampak sekitar 9% lebih kecil dalam TB, dan ambang batas `10` GB sebenarnya berarti 10,74 GB desimal.
Nilai ambang batas dalam pengaturan yang ada tetap seperti yang dimasukkan dan kini berarti jumlah desimal yang ditampilkan.

---

## Instal dan mulai {#install-and-start}

### Disarankan: penginstal mandiri {#recommended-self-contained-installer}

Unduh penginstal yang sesuai dari [rilis GitHub terbaru](https://github.com/andrewtheart/DiskActivityMonitor/releases/latest):

- `DiskActivityMonitor-Setup-<version>-x64.exe` untuk PC Windows 64-bit biasa.
- `DiskActivityMonitor-Setup-<version>-x86.exe` untuk Windows 32-bit.

Penginstal ini bersifat mandiri; komputer target tidak memerlukan runtime .NET yang diinstal terpisah. Penginstal menginstal:

- Layanan Windows `DiskActivityMonitor`, yang berjalan sebagai LocalSystem dan dimulai secara otomatis.
- Dasbor baki.
- Integrasi Menu Mulai dan, secara opsional, startup saat masuk.

### Menginstal ulang atau memutakhirkan {#reinstalling-or-upgrading}

Penyiapan menghentikan baki yang sedang berjalan, menghentikan dan membatalkan pendaftaran layanan yang ada, menunggu hingga Windows
benar-benar menghapus pendaftarannya, mengganti file, lalu mendaftarkan layanan lagi. Jika
penginstalan dibatalkan setelah pendaftaran layanan dibatalkan, penyiapan memulihkan pendaftaran tersebut dari
biner layanan apa pun yang masih ada di disk.

Anda akan diberi dua pertanyaan jika data sebelumnya ada. Keduanya menawarkan dua tombol yang sama:
**Hapus data yang ada** di kiri dan **Pertahankan data yang ada** di kanan, dengan opsi mempertahankan
sebagai fokus default.

1. **Pengaturan** - pertahankan ambang batas, preferensi, dan kredensial API yang ada, atau mulai dari
   default.
2. **Database** - pertahankan riwayat pemantauan Anda atau mulai database baru yang kosong. Prompt menampilkan
   jalur database, ukurannya, kapan pengumpulan dimulai, dan kapan terakhir diperbarui. Jika Anda memilih
   untuk menghapus, `diskactivity.db` yang ada beserta file jurnal `-wal`/`-shm`-nya diganti namanya menjadi
   `diskactivity-replaced-<timestamp>.db` di folder yang sama, sehingga tidak ada yang benar-benar dihapus dan Anda
   dapat menghapus atau memeriksa ulang arsip tersebut sendiri.

Kedua prompt dilewati saat penyiapan dijalankan dengan `/SUPPRESSMSGBOXES`; dalam hal ini default
(pertahankan pengaturan, pertahankan database) berlaku.

### Peluncuran pengembangan {#development-launch}

Dari root repositori:

```powershell
.\run.ps1
```

Paksa build terlebih dahulu:

```powershell
.\run.ps1 -Build
```

Atau mulai proses pengembangan layanan dan baki secara terpisah:

```powershell
.\scripts\run-dev.ps1
```

Menjalankan pengumpul tanpa hak administrator didukung untuk pengembangan, tetapi atribusi proses ETW dan sebagian data SMART/keandalan mungkin tidak tersedia. Pengumpul kemudian beralih ke penghitung I/O proses Win32 yang cakupannya lebih luas.

### Penginstalan layanan dengan skrip {#scripted-service-installation}

Dari prompt PowerShell dengan hak administrator di root repositori:

```powershell
.\scripts\install.ps1
```

Ini memublikasikan file staging di bawah direktori `publish` repositori, menyalin file yang dapat dijalankan ke direktori `%ProgramFiles%\Disk Activity Monitor Dev` yang dilindungi ACL, membuat ulang layanan dari jalur terlindungi tersebut, memulainya, menambahkan pintasan Startup, dan membuka dasbor.

---

## Tur dasbor {#dashboard-tour}

### Header {#header}

- **Pemilih disk:** memilih satu disk fisik atau **Semua disk**. Drive yang saat ini terdeteksi
  oleh pengumpul dicantumkan terlebih dahulu, dengan SSD di urutan teratas. Saat pertama kali dibuka, dasbor memilih SSD
  tempat Windows terinstal jika ada. Mode semua disk menjumlahkan nilai ringkasan, tren, dan
  throughput; grafik langsung tetap menampilkan seri baca/tulis terpisah untuk setiap disk. Keausan SMART, persentase
  TBW, dan waktu hingga TBW tetap per drive karena nilai kesehatan tersebut tidak dapat digabungkan dengan aman.
- **Drive yang diganti atau dicabut:** riwayat, total seumur pakai, serta pengaturan TBW dan peringatan
  per drive dimiliki oleh drive fisik, yang dikenali dari pengidentifikasi yang dilaporkan Windows untuknya, bukan
  dari nomor disk Windows-nya, yang dapat berubah setelah disambungkan ulang atau dimulai ulang. Drive yang tidak
  lagi tersambung tetap menyimpan riwayatnya dan dicantumkan sebagai **tidak tersambung**; drive lain yang
  menerima nomor disk lamanya dimulai dengan riwayat dan pengaturannya sendiri.
- **Segarkan:** langsung membaca ulang data saat ini.
- **Pengaturan:** beralih antara dasbor dan konfigurasi yang dapat diedit.

### Kartu ringkasan {#summary-cards}

Kartu menampilkan:

- Penulisan hari ini.
- Penulisan dalam 24 jam terakhir.
- Penulisan dalam tujuh hari terakhir.
- Perkiraan waktu hingga nilai TBW yang dikonfigurasi pada laju tulis terkini.

### Panel ketahanan SSD {#ssd-endurance-panel}

Panel ini menampilkan:

- Nilai TBW atau rentang nilai yang dikonfigurasi.
- Masa pakai drive terpakai.
- Byte seumur pakai yang ditulis/dibaca jika drive menyediakannya.
- Waktu hingga nilai TBW.
- Rata-rata penulisan terkini per jam, hari, dan minggu.

### Bagan tren {#trend-chart}

Garis **Total yang ditulis dari waktu ke waktu** dapat menampilkan:

- **1 jam:** satu jam terakhir.
- **24 jam:** satu hari terakhir.
- **7 hari:** satu minggu terakhir.
- **30 hari:** satu bulan terakhir.
- **Kustom:** tanggal mulai (**Dari**) dan tanggal akhir (**Hingga**) yang Anda pilih. Tanggal akhir bersifat inklusif; memilih hari ini
  berarti berakhir pada waktu saat ini.

Kartu melaporkan kenaikan absolut selama rentang tersebut dan laju rata-rata per jam, hari, atau minggu.
Bagan secara otomatis memilih titik berskala menit, jam, atau hari agar rentang panjang tetap mudah dibaca.
Arahkan penunjuk ke bagan dan gunakan gulir roda mouse atau gestur gulir touchpad untuk berpindah ke rentang waktu yang lebih pendek atau
lebih panjang. Grafik aktivitas langsung mendukung gestur yang sama dalam rentang
retensi yang dikonfigurasi. Arahkan penunjuk ke titik sudut garis untuk melihat stempel waktu lokal dan nilai numeriknya yang tepat. Batang dan
segmen donat memiliki perilaku tooltip nilai tepat yang sama.

Jika disk melaporkan byte seumur pakai yang ditulis melalui SMART/NVMe, ujung garis saat ini
dipatok pada nilai drive tersebut. Nilai sebelumnya direkonstruksi dengan mengurangkan penulisan fisik yang
dicatat oleh pengumpul. Jika penulisan seumur pakai tidak tersedia, garis tersebut adalah total penulisan fisik
kumulatif yang dicatat sejak pemantauan dimulai. Periode saat layanan atau komputer berhenti
tidak diketahui; bagan tidak mengarang penulisan atau menyebarkannya di celah tersebut.

### Throughput {#throughput}

Kartu throughput menampilkan MB/s rata-rata, median, dan menit tersibuk untuk 1 jam, 24 jam, 7 hari, atau 30 hari.

Rata-rata dan median hanya menggunakan menit saat pengumpul benar-benar memantau dan membaca penghitung setiap
disk yang dipilih. Menit yang dipantau tanpa aktivitas disk dihitung sebagai nol; menit yang terlewat
karena layanan atau komputer berhenti, atau karena penghitung disk yang dipilih tidak dapat
dibaca, tidak dihitung. Kartu menampilkan cakupan pemantauan untuk periode yang dipilih. Jika cakupan mencapai
ambang batas cakupan tinggi yang dikonfigurasi, kartu juga menampilkan rata-rata waktu kalender. Di bawah ambang batas tersebut,
rata-rata kalender ditahan, alih-alih memperlakukan waktu yang hilang sebagai waktu diam.

### Tampilan bagan dan panel yang dapat diciutkan {#chart-appearance-and-collapsible-panels}

Klik kanan grafik dasbor dan pilih **Konfigurasikan bagan** untuk mengedit warna seri yang terlihat.
Grafik langsung menyediakan satu warna baca dan satu warna tulis untuk setiap disk yang dipilih; metrik agregat memiliki
warnanya sendiri. Masukkan warna heksadesimal enam digit atau gunakan pemilih warna Windows. Pengaturan pengganti ini
disimpan untuk pengguna Windows saat ini.

Setiap kartu dasbor dan pengaturan tingkat atas memiliki tanda chevron kecil di kanan atas. Menciutkan kartu
membuat judulnya tetap terlihat dan statusnya diingat untuk pengguna Windows saat ini.

### Proses dan Pusat peringatan {#processes-and-alert-center}

- **Permintaan tulis aplikasi teratas** mengurutkan penulisan logis tingkat proses untuk rentang waktu yang dipilih.
- **Pusat peringatan** menampilkan peringatan yang tidak diabaikan dari satu jam terakhir.
- **Pencarian peringatan** memfilter baris Pusat peringatan yang terlihat menurut judul atau pesan; pencocokan tidak peka huruf besar/kecil.
- **Semua peringatan** membuka riwayat peringatan lengkap yang disimpan, termasuk catatan yang diabaikan.

### Perilaku baki {#tray-behavior}

Menutup dasbor hanya menyembunyikannya; pengumpulan tetap berjalan. Gunakan ikon baki untuk membukanya kembali. Menu baki berisi:

- Buka dasbor.
- Buka folder data.
- Keluar.

Keluar dari aplikasi baki tidak menghentikan layanan Windows.

### Drive yang dipantau {#monitored-drives}

**Pengaturan -> Drive yang dipantau** menampilkan setiap drive yang tercatat. Hanya yang dicentang yang
dipantau. Selama Anda belum memilih, jenis drive yang menentukan:

- SSD, termasuk drive Optane, dipantau.
- Hard disk, disk virtual, dan drive dengan media yang tidak diketahui tidak dipantau. Disk virtual adalah
  disk yang disediakan perangkat lunak: disk RAM atau VHD yang dipasang. Media banyak drive USB tidak
  diketahui, jadi centang sendiri jika drive itu adalah SSD.
- Drive tempat Windows berjalan dipantau, apa pun jenisnya.

Mengetahui jenisnya tidak membaca atau menulis data di drive. Drive disket dan drive optik tidak ditampilkan,
karena Windows tidak menyediakan penghitung disk fisik untuk keduanya.

Simpan untuk menerapkan perubahan. Selama suatu drive tidak dipantau:

- Pengumpul tidak mencatat pembacaan dan penulisannya, tidak membaca data SMART-nya, dan tidak ada peringatan
  drive maupun kesalahan pengontrol untuk drive itu. Untuk data SMART, perubahan berlaku mulai pemindaian
  drive berikutnya, dalam lima menit.
- File pada huruf drive-nya tidak dihitung dalam total proses maupun riwayat per file. Ini memerlukan ETW:
  penghitung cadangan Win32 tidak dapat mengetahui drive mana yang ditulisi suatu proses.
- **Semua disk** dan tooltip baki hanya mencakup drive yang dipantau. Pilih drive itu sendiri untuk melihat
  riwayat yang sudah tercatat; tidak ada yang dihapus.
- Waktu saat drive dikecualikan dihitung sebagai tidak dipantau, bukan tidak aktif, sehingga laju
  penulisannya tetap benar ketika Anda memantaunya lagi.

Windows tetap ditanya drive mana yang ada, sehingga drive itu tetap muncul dalam daftar. **Jalankan
pemindaian SMART langsung** dari salah satu peringatan lamanya tetap membacanya.

---

## Ketahanan SSD dan masa pakai drive terpakai {#ssd-endurance-and-drive-life-used}

### Nilai TBW {#rated-tbw}

TBW berarti **terabytes written** (terabyte yang ditulis), nilai ketahanan tulis dari pabrikan. Konfigurasikan nilai untuk setiap SSD bila memungkinkan. Jika nilainya tidak diketahui, dasbor menggunakan dan memberi label **perkiraan 150 hingga 600 TBW** yang konservatif.

Nilai dapat berupa:

- Nilai tunggal, seperti `600 TBW`.
- Rentang bawah/atas jika model atau kapasitas pastinya tidak pasti.

Pengaturan menyediakan pilihan eksplisit **Nilai tunggal** / **Rentang nilai**. Mode rentang memerlukan nilai maksimum yang lebih besar dari minimum. Rentang di dasbor selalu ditampilkan dari rendah ke tinggi, misalnya `Masa pakai drive terpakai: 3% hingga 10%`.

### Presisi masa pakai drive terpakai {#drive-life-used-precision}

Jika telemetri penulisan seumur pakai dan nilai TBW sama-sama tersedia, masa pakai drive terpakai dihitung sebagai:

$$
\text{Masa pakai drive terpakai} = \frac{\text{Byte seumur pakai yang ditulis}}{\text{Nilai TBW dalam byte}} \times 100
$$

Dasbor menampilkan hingga dua angka desimal. Misalnya, dasbor dapat menampilkan `~10.38%`.

Banyak drive menyediakan bidang keausan SMART bawaannya hanya sebagai bilangan bulat. Jika nilai TBW drive ini
dikonfigurasi, perhitungan penulisan seumur pakai/TBW yang presisi menjadi angka utama dan nilai SMART
persen bulat ditampilkan sebagai konteks pendukung. Jika nilainya hanya rentang default
yang diasumsikan, keausan SMART milik drive itu sendiri yang menjadi angka utama, dan porsi dari rentang yang diasumsikan
ditampilkan sebagai konteks, karena nilai generik bukan bukti tentang drive ini. Jika penulisan seumur pakai
tidak tersedia, dasbor menggunakan nilai keausan SMART persen bulat dari drive; jika keausan SMART
tidak tersedia, dasbor menggunakan penulisan seumur pakai terhadap nilai apa pun yang berlaku.

### Catatan tentang proyeksi {#projection-caveats}

Nilai proyeksi tahun hingga TBW menggunakan rata-rata terkini per waktu yang dipantau dan hanya ditampilkan jika
cakupan pemantauan terkini mencapai ambang batas cakupan tinggi yang dikonfigurasi. Ini mencegah layanan yang lama
dimatikan membuat masa pakai drive tampak lebih panjang secara artifisial. Ini bukan prediksi kegagalan atau
perhitungan garansi. Perubahan beban kerja dapat mengubah proyeksi secara signifikan.

Cakupan untuk suatu drive hanya menghitung menit saat penghitung kinerja drive itu sendiri dibaca.
Jika Windows berhenti mengembalikan pembacaan untuk satu drive sementara pengumpul tetap berjalan, menit tersebut
dianggap hilang untuk drive itu, bukan diam: menit tersebut menurunkan cakupannya, dan laju tulisnya
dihitung dari menit saat drive tersebut diukur. Drive yang tersambung tetapi diam tetap memiliki cakupan
penuh, karena penghitungnya mengembalikan pembacaan nol yang valid. Drive yang terputus tidak
diharapkan untuk dibaca, sehingga ketidakhadirannya tidak menurunkan cakupan. Jika suatu drive tidak terukur selama dua
menit berturut-turut, layanan mencatat peringatan yang menyebutkan drive dan kesalahan penghitungnya, serta peringatan
lain saat pembacaannya pulih.

Setelah riwayat yang cukup tersedia untuk **Rentang cakupan ketahanan** yang dikonfigurasi, cakupan terkini adalah
nilai bergulir selama jumlah hari tersebut (default 7, dapat dikonfigurasi dari 1 hingga 365). Setiap menit baru yang dipantau
juga menghapus menit dari tepat satu rentang cakupan sebelumnya. Karena itu, cakupan dapat
tetap tidak berubah selama pemantauan aktif saat menit yang dipantau menggantikan menit lain yang juga dipantau;
cakupan naik saat menit lama yang hilang keluar dari rentang. Dasbor menampilkan
persentase sekaligus jumlah menit yang dipantau/diminta agar perilaku ini terlihat.

### Peringatan ketahanan {#endurance-alerts}

Profil default berlaku untuk setiap SSD dan memiliki tiga kondisi yang dapat diaktifkan secara terpisah:

- **Perkiraan waktu hingga batas ketahanan** kurang dari **1 tahun**.
- **Sisa ketahanan yang dilaporkan SMART** turun hingga **20% atau kurang**. Kondisi ini hanya menggunakan nilai keausan
  SMART/NVMe milik drive itu sendiri.
- **Penulisan seumur pakai mencapai 80% dari nilai TBW** (rentang yang diterima 1-1000%). Dengan rentang nilai
  yang dikonfigurasi, persentase diukur terhadap batas bawah. Pengaturan yang disimpan oleh versi
  sebelum 1.4.18, ketika kondisi persentase sisa juga mencakup konsumsi TBW, mewarisi
  pilihan tersebut: kondisi ini hanya diaktifkan jika kondisi persentase sisa diaktifkan, dengan nilai
  `100 - remaining%` (misalnya, sisa 5% menjadi 95% dari TBW).

Setiap kondisi menggunakan bukti paling spesifik yang tersedia:

| Kondisi | Sumber, menurut urutan preferensi |
|---|---|
| Sisa ketahanan yang dilaporkan SMART | Hanya keausan SMART drive. Drive yang tidak melaporkan keausan tidak pernah memicunya. |
| Penulisan seumur pakai vs TBW | Nilai yang dikonfigurasi untuk drive ini. Rentang default yang diasumsikan hanya digunakan jika drive tidak melaporkan keausan SMART. |
| Perkiraan waktu hingga batas ketahanan | Nilai yang dikonfigurasi untuk drive ini; jika tidak ada, keausan SMART 100%, diekstrapolasi dari laju keausan drive; jika tidak ada, rentang default yang diasumsikan. |

Drive NVMe terus menghitung keausan melewati 100% setelah ketahanan nilainya terlampaui (hingga 255%), dan
nilai tersebut tetap dipertahankan: drive yang melaporkan 115% terpakai memiliki sisa 0%.

Ekstrapolasi SMART membagi penulisan seumur pakai dengan keausan yang dilaporkan. Karena drive melaporkan
persentase bulat, proyeksi ditampilkan sebagai rentang antara `w%` dan `w+1%` terpakai, dan ujung yang lebih pendek
dibandingkan dengan ambang batas.

Setiap pemberitahuan menyebutkan pengukuran yang memicunya, menyatakan apakah nilai TBW
dikonfigurasi atau diasumsikan, dan menyertakan keausan SMART drive jika dilaporkan, ditempatkan tepat setelah
alasan pertama agar tetap terlihat saat Windows memperpendek pemberitahuan yang panjang. Hanya keausan SMART,
yaitu pengukuran keausan oleh drive itu sendiri, yang menghasilkan saran untuk merencanakan penggantian. Nilai TBW
yang dikonfigurasi adalah anggaran penulisan, bukan titik akhir masa pakai, sehingga pemberitahuan berbasis TBW menyarankan
pencadangan dan pemantauan kesehatan SMART. Jika satu-satunya bukti adalah nilai TBW yang diasumsikan,
pemberitahuan menyarankan untuk mengatur nilai TBW drive (atau menggunakan **Cari nilai TBW**).

Jika penulisan seumur pakai sudah melewati target TBW, pemberitahuan dan dasbor menyatakannya
("Tercapai", atau "Batas bawah tercapai" untuk rentang), alih-alih memprediksi sisa waktu.
Terlampauinya target adalah fakta yang diketahui, sehingga dilaporkan bahkan sebelum cakupan pemantauan cukup untuk
proyeksi laju tulis; demikian pula, jika tidak ada nilai TBW per drive yang dikonfigurasi, drive yang keausan SMART-nya
sudah mencapai atau melebihi 100% memicu kondisi perkiraan waktu tanpa memerlukan
penghitung penulisan seumur pakai. Mencapai nilai TBW bukan berarti
akhir masa pakai; periksa keausan SMART untuk pengukuran drive itu sendiri. Drive yang dipantau penuh dan tidak menulis
apa pun baru-baru ini tidak memiliki laju tulis untuk diproyeksikan, dan dasbor, CLI, serta pemberitahuan menyatakannya
alih-alih meminta cakupan pemantauan yang lebih tinggi. Jika nilai TBW efektif adalah 0 (misalnya
`defaultSsdTbw` diatur ke 0 tanpa nilai per drive), persentase TBW dan waktu hingga TBW tidak ditampilkan
dan hanya kondisi berbasis SMART yang dapat terpicu.

Nilai waktu menerima **hari**, **bulan**, atau **tahun**. Pilih **Semua disk** sebelum
membuka Pengaturan untuk mengedit profil default. Pilih satu disk dan aktifkan **Ganti default untuk
disk ini** untuk menentukan kondisi yang berbeda khusus untuk drive tersebut. Menghapus penggantian segera
mengembalikannya ke profil global.

Proyeksi berbasis TBW mengurangkan penulisan seumur pakai jika drive menyediakannya; jika tidak, penulisan yang teramati
sejak pemantauan dimulai. Penulisan yang terjadi sebelum pemantauan dimulai kemudian tidak diketahui, sehingga dasbor, perintah
`dam endurance`, dan pemberitahuan semuanya menyatakan bahwa proyeksi mungkin terlalu optimistis.
Proyeksi hanya dievaluasi jika cakupan pemantauan memadai. Kondisi yang
terlampaui membuat baris Pusat peringatan dan pemberitahuan Windows bawaan. Keduanya menawarkan
pilihan penundaan yang sama: 5 menit, 30 menit, 1 jam, 1 hari, dan 1 minggu. Penundaan ini hanya berlaku untuk aturan ketahanan
disk tersebut; disk lain dan kelompok peringatan lain tetap berjalan normal.

---

## Pencarian nilai TBW {#rated-tbw-lookup}

### Penyiapan terpandu {#guided-setup}

Jika kunci Serper belum dikonfigurasi, startup baki normal menawarkan penyiapan pencarian online opsional:

- **Konfigurasikan:** membuka langkah penyiapan Serper.
- **Jangan sekarang:** menutup prompt; prompt muncul lagi pada startup berikutnya.
- **Jangan tampilkan lagi:** menyembunyikan prompt startup.

Anda dapat membuka kembali penyiapan terpandu dari Pengaturan kapan saja.

### Pilih metode analisis {#choose-an-analysis-method}

Pengaturan menawarkan dua pilihan berbeda:

- **Verifikasi Foundry Local:** menggunakan model di perangkat untuk mengekstrak klaim, lalu memvalidasi setiap klaim terhadap bukti sumber.
- **Penguraian bukti khusus Serper:** mode terbatas yang tidak pernah menginstal atau memulai Foundry. Mode ini secara deterministik hanya menerima nilai TBW yang secara eksplisit terkait dengan kapasitas model yang diminta dalam judul/cuplikan Serper.

Kedua mode memerlukan tindakan eksplisit **Terapkan nilai** atau **Terapkan rentang** sebelum mengubah nilai drive. Jika beberapa nilai yang didukung sumber saling berbeda, menerapkan rentang lengkap akan mempertahankan ketidakpastian tersebut.

### Instal Foundry Local dari dalam aplikasi {#install-foundry-local-in-app}

Jika jendela pencarian melaporkan bahwa Foundry Local tidak ada, pilih **Instal Foundry Local**.
Aplikasi kemudian:

1. Menggunakan Windows Package Manager untuk menginstal paket resmi `Microsoft.FoundryLocal` yang persis
  dari sumber `winget`.
2. Memverifikasi penginstalan dengan `foundry --version`.
3. Memeriksa model di perangkat yang kompatibel.
4. Menawarkan unduhan model terpisah jika masih diperlukan, lalu melanjutkan pencarian.

Penginstalan hanya dimulai setelah Anda memilih tombol tersebut. Perjanjian paket dan sumber diterima
untuk penginstalan yang diminta tersebut, dan Windows mungkin meminta persetujuan. Jika `winget` tidak tersedia,
instal atau perbarui **Penginstal Aplikasi** dari Microsoft Store dan coba lagi. Prasyarat Microsoft
saat ini untuk Foundry Local mencakup Windows 11 versi 24H2 atau yang lebih baru dan perangkat keras GPU yang mendukung DirectX 12;
sistem yang tidak didukung akan menerima pesan kesalahan pengelola paket di jendela tersebut.

### Privasi dan aliran data {#privacy-and-data-flow}

Pencarian Foundry menggunakan dua tahap:

1. **Pencarian web Serper:** mengirim model drive dan istilah pencarian ke Serper.
2. **Verifikasi Foundry Local:** menganalisis bukti yang dikembalikan secara lokal di komputer.

Aplikasi menolak nilai kandidat yang tidak didukung secara eksplisit oleh teks sumber atau tidak cocok dengan kapasitas drive yang diminta.

Mode khusus Serper melakukan pencarian web yang sama tetapi mengganti tahap 2 dengan penguraian deterministik. Mode ini diberi label yang jelas sebagai mode terbatas dan tidak mengklaim verifikasi AI lokal.

### Penyimpanan kunci API {#api-key-storage}

Kunci API Google dan Serper disimpan per pengguna Windows di:

`%LOCALAPPDATA%\DiskActivityMonitor\ai-secrets.json`

Kunci dienkripsi menggunakan DPAPI Windows dengan cakupan `CurrentUser`. Kunci yang dienkripsi untuk satu akun Windows tidak dapat didekripsi oleh akun lain. Bidang kunci lama berformat teks biasa dimigrasikan ke bidang terlindungi saat dimuat.

Alternatif berupa variabel lingkungan juga didukung:

- `SERPER_API_KEY`
- `GOOGLE_API_KEY`
- `GOOGLE_CSE_ID`

Serper adalah penyedia default dan yang disarankan untuk pengguna baru. Google Custom Search tetap tersedia hanya untuk pelanggan lama.

### Menjalankan pencarian {#run-a-lookup}

1. Pilih SSD.
2. Klik kanan lencana nilai TBW (**ditetapkan**/**perkiraan**).
3. Pilih **Cari nilai TBW**.
4. Tinjau sumber, kesepakatan sumber, dan nilai kandidat.
5. Pilih **Terapkan nilai** untuk satu nilai atau **Terapkan rentang** untuk mempertahankan nilai yang didukung tetapi saling bertentangan.

Tidak ada yang berubah sampai kandidat diterapkan secara eksplisit.

---

## Peringatan, pengabaian, dan penundaan {#alerts-dismissal-and-snoozing}

### Jenis peringatan {#alert-types}

Pengumpul dapat memunculkan peringatan untuk:

- Penulisan SSD tinggi dalam satu jam.
- Penulisan SSD tinggi atau kritis dalam 24 jam.
- Penulisan tingkat proses yang tinggi dalam satu jam.
- Penulisan gabungan proses yang tinggi.
- Sisa ketahanan yang dilaporkan SMART, penulisan seumur pakai yang mencapai porsi tertentu dari nilai TBW, atau
  perkiraan waktu hingga batas ketahanan yang turun di bawah ambang batas yang dikonfigurasi.
- Kesalahan pengontrol berulang (peristiwa Disk 11 Windows).

Masa jeda mencegah aturan dan cakupan yang sama membuat peringatan secara terus-menerus.

### Pusat peringatan {#alert-center}

Pusat peringatan utama menampilkan satu baris terkelompok per aturan untuk kejadian yang tidak diabaikan dalam satu jam terakhir. Pengulangan diringkas dengan hitungan.

### Mengabaikan peringatan {#dismiss-an-alert}

Gunakan salah satu cara berikut:

- Tombol **x** pada baris.
- Klik kanan dan pilih **Abaikan dari Pusat peringatan**.

Karena satu baris dapat mewakili beberapa kejadian berulang, mengabaikan baris tersebut akan mengabaikan setiap kejadian yang diwakilinya. Pengabaian tetap berlaku setelah dimulai ulang.

Pengabaian **tidak** menonaktifkan aturan peringatan. Kejadian berikutnya dapat muncul lagi.

### Melihat atau memulihkan peringatan yang diabaikan {#view-or-restore-dismissed-alerts}

1. Pilih **Semua peringatan** di kanan atas Pusat peringatan.
2. Cari catatan yang ditandai **Diabaikan**.
3. Pilih **Pulihkan** agar kejadian tersebut dapat muncul lagi di Pusat peringatan utama (jika masih berada dalam rentang satu jam).

Catatan yang diabaikan tetap tersimpan hingga pemangkasan retensi normal menghapusnya.

### Menunda dibandingkan mengabaikan {#snooze-versus-dismiss}

- **Abaikan** menyembunyikan kejadian peringatan yang tercatat.
- **Tunda proses** meredam peringatan baru untuk satu proses hingga waktu yang dipilih. Peringatan per proses
  memeriksa tiga penulis terberat dalam satu jam terakhir yang tidak ditunda, sehingga proses yang ditunda tidak pernah
  menyembunyikan proses lain yang melampaui ambang batas.
- **Tunda peringatan ketahanan** hanya meredam aturan ketahanan disk tersebut hingga waktu yang dipilih.
- **Tunda semua peringatan** meredam semua evaluasi peringatan baru hingga waktu yang dipilih.

Gunakan pengabaian setelah Anda meninjau pemberitahuan. Gunakan penundaan saat Anda memperkirakan beban kerja yang sudah diketahui dan untuk sementara tidak menginginkan peringatan baru.

### Ikon baki {#tray-icon}

Ikon baki mencerminkan peringatan terburuk yang tidak diabaikan dalam rentang satu jam terakhir:

- Hijau: tidak ada peringatan tingkat peringatan/kritis yang terlihat.
- Kuning: peringatan.
- Merah: kritis.

Mengarahkan penunjuk ke ikon menampilkan jumlah data yang ditulis hari ini ke satu drive. Pilih drive tersebut di
**Pengaturan -> Peringatan aktivitas tulis -> Drive yang ditampilkan di tooltip ikon baki**. **Otomatis** memilih
SSD tempat Windows terinstal; jika tidak ada, SSD pertama yang tersambung; jika tidak ada SSD sama sekali, drive tempat
Windows terinstal. Drive pilihan yang tidak tersambung akan kembali ke Otomatis hingga drive tersebut tersambung lagi.
Drive yang tidak melaporkan nomor seri maupun pengidentifikasi unik tidak dapat dikenali setelah
dicabut, jadi pilih drive tersebut lagi setelah menyambungkannya kembali. Jika database pemantauan diatur ulang dan
drive yang tercatat untuk pilihan Anda ternyata drive yang berbeda, tooltip kembali ke
Otomatis.

Label SSD/HDD berasal dari jenis media yang dilaporkan Windows. Drive lama sering kali tidak melaporkan
jenis media; pemantau kemudian menggunakan kecepatan putar drive, lalu menanyakan kepada drive apakah drive tersebut memiliki penalti
pencarian (seek penalty; hanya disk berputar yang memilikinya). Tanpa jawaban, drive yang disebut Windows sebagai disk berputar dengan
kecepatan yang tidak diketahui dianggap HDD dan drive NVMe dianggap SSD. Jika tidak, drive ditampilkan sebagai **media tidak diketahui**,
bukan ditebak sebagai SSD. Disk yang disediakan perangkat lunak, seperti disk RAM atau VHD yang dipasang,
ditampilkan sebagai **disk virtual**. Seperti hard disk, disk virtual dan drive dengan media yang tidak
diketahui tidak mendapatkan peringatan volume tulis SSD atau ketahanan, meskipun pengaturan peringatan
disimpan untuknya.

---

## Pemindaian SMART langsung {#live-smart-scan}

Peringatan kesalahan pengontrol memiliki tindakan konteks bernama **Jalankan pemindaian SMART langsung**.

Pemindaian ini hanya-baca. Pemindaian menggabungkan bukti yang tersedia dari:

- Status kesehatan, status operasional, dan detail operasional `MSFT_PhysicalDisk`.
- Penghitung kesalahan `MSFT_StorageReliabilityCounter` dan suhu operasional maksimum drive yang ditetapkan
  pabrikan. Windows hanya mengembalikan data ini ke proses dengan hak administrator, sehingga dasbor tanpa hak administrator melewatinya.
- Identitas/status `Win32_DiskDrive`.
- Halaman log SMART/Health NVMe langsung `0x02` jika tersedia.
- Jumlah kesalahan pengontrol yang diwakili oleh peringatan tersebut.

Nilai yang dilaporkan Windows dan telemetri SMART langsung ditampilkan terpisah, masing-masing diberi label
sumbernya, sehingga Anda dapat melihat saat keduanya tidak sesuai; nilai nol yang diukur oleh drive ditampilkan sebagai nol. Nilai
yang tidak dilaporkan oleh sumber mana pun ditampilkan sebagai **Tidak dilaporkan**, bukan dianggap sehat, dan disk yang tidak dapat
ditemukan oleh sumber mana pun dilaporkan sebagai tidak tersedia. Kesehatan Windows dicocokkan ke disk menurut nomor disk
lokalnya, dan ditampilkan sebagai **Tidak dilaporkan** jika pencocokan tersebut ambigu. Setiap kueri Windows berhenti
menunggu hasil setelah 10 detik.

Peringatan kritis NVMe didekodekan menjadi flag-flagnya. Peringatan yang hanya melaporkan suhu
di luar ambang batas drive (terlalu panas atau terlalu dingin) dinilai sebagai perlu perhatian, karena drive pulih
setelah suhunya kembali ke rentang yang ditetapkan; flag lainnya dinilai kritis. Status
operasional Windows seperti media gagal, kesalahan IO, kesalahan perangkat keras, dan tidak dapat digunakan dinilai
kritis.

Kemungkinan tingkat hasil meliputi sehat, perlu perhatian, kritis, terbatas, dan tidak tersedia.

### Keterbatasan USB, RAID, dan disk virtual {#usb-raid-and-virtual-disk-limitations}

Banyak bridge USB, pengontrol RAID, disk virtual, dan sebagian driver penyimpanan tidak meneruskan perintah SMART. **Terbatas** berarti telemetri tidak dapat dibaca; ini tidak membuktikan bahwa disk atau koneksinya sehat.

Untuk kesalahan pengontrol yang berulang:

1. Cadangkan data penting.
2. Coba kabel dan port yang berbeda.
3. Hindari hub tanpa daya.
4. Periksa daya dan pendinginan wadah drive.
5. Bandingkan perilakunya melalui sambungan SATA/NVMe langsung jika memungkinkan.
6. Periksa peristiwa System Windows untuk melihat apakah kesalahan berulang.

---

## Permintaan tulis aplikasi teratas {#top-application-write-requests}

Tabel proses menjawab perangkat lunak mana yang meminta penulisan file. Tabel ini tidak mengaitkan setiap penulisan disk fisik dengan suatu proses.

Rentang waktu yang dapat dipilih berkisar dari 1 menit terakhir hingga 1 tahun terakhir. Entri `svchost` menyertakan nama layanan yang di-host jika Windows menyediakannya.

Untuk atribusi berbasis ETW yang akurat, jalankan pengumpul sebagai layanan LocalSystem yang terinstal atau jalankan pengumpulan pengembangan dengan hak administrator. Jika ETW gagal dimulai, pengumpul mencatat peringatan dan menggunakan penghitung I/O proses Win32 kumulatif, yang juga mencakup I/O pipe/perangkat sehingga menghitung aktivitas terkait disk secara berlebih.

Jika sesi ETW yang sedang berjalan berhenti dengan sendirinya, pengumpul mendeteksinya pada sampel berikutnya, mencatat kesalahan
di log peristiwa Application Windows (sumber **DiskActivityMonitor.Service**), mempertahankan I/O yang sudah
dihitung, dan memulai sesi ETW baru. I/O proses sejak sesi berhenti hingga sesi
diganti tidak tercatat; log dan `dam status` mencantumkan kedua waktunya, sehingga celah tersebut dapat diidentifikasi. Jika
ETW tidak dapat dimulai ulang, atau berhenti lagi dalam satu jam setelah dimulai ulang, pengumpul beralih ke
penghitung Win32 hingga layanan dimulai ulang dan memunculkan peringatan **Pelacakan penulisan proses beralih ke penghitung
Win32**. `dam status` menampilkan mode pelacakan yang digunakan dan gangguan terakhir.

### Mengapa begitu banyak yang dikaitkan dengan "System" {#why-so-much-is-attributed-to-system}

`System` adalah kernel Windows itu sendiri (PID 4), bukan aplikasi. Penulisannya dilakukan oleh komponen
kernel atas nama seluruh mesin:

- **pengelola cache** yang menyimpan halaman yang diubah oleh aplikasi lain,
- pembaruan **metadata dan jurnal NTFS** (`$Mft`, `$LogFile`, `$Bitmap`, `$UsnJrnl`),
- **pengelola memori** yang menulis `pagefile.sys`,
- **driver** mode kernel dan driver filter.

Jadi nama proses tidak dapat mengidentifikasi pekerjaannya - file targetnya yang dapat.

### File yang ditulis suatu proses {#which-files-a-process-wrote}

Klik ikon info kecil pada baris di **Permintaan tulis aplikasi teratas** untuk membuka rincian per file
untuk proses tersebut, atau pindahkan fokus keyboard ke ikon tersebut dan tekan Enter. Mengarahkan penunjuk ke
ikon hanya menampilkan tooltip-nya. Setiap file menampilkan
porsi ukurannya, klasifikasi (metadata NTFS, file halaman, hive
registri, disk virtual, indeks pencarian, Defender, log peristiwa, salinan bayangan, sementara, file log, database,
jalur jaringan), dan satu baris yang menjelaskan penyebab jenis penulisan tersebut. Membukanya untuk `System`
juga menampilkan penjelasan kernel di atas.

Data yang sama tersedia dari CLI:

```powershell
dam files System --minutes 60 --count 15
```

Atribusi per file memerlukan pengumpul ETW dan dikendalikan di Pengaturan:

| Pengaturan | Default | Arti |
|---|---|---|
| Catat file yang ditulis oleh setiap proses | aktif | Sakelar utama untuk atribusi per file. |
| File yang disimpan per proses / menit | 15 | File tersibuk yang disimpan untuk setiap proses setiap menit. |
| Minimum per file (KB/mnt) | 64 | File di bawah nilai ini dalam satu menit digabungkan ke baris agregat file lainnya. |
| Riwayat file (hari) | 30 | Baris per file jauh lebih banyak, sehingga kedaluwarsa lebih cepat daripada ringkasan proses. Dapat dikonfigurasi dari 1 hingga 365 hari. |
| File yang dilacak di memori | 20000 | Batas atas jumlah file berbeda yang dilacak di antara sampel. |
| Baris yang dimuat per halaman | 100 | Baris proses/file yang ditambahkan sekaligus dalam tampilan semua disk. Dapat dikonfigurasi dari 25 hingga 1000. |

Karena adanya batas ukuran minimum, file yang tercantum biasanya mencakup sebagian besar - bukan seluruh - penulisan
logis suatu proses; jendela rincian menyatakan porsi tepatnya.

### Aktivitas file di seluruh disk {#file-activity-across-disks}

Pilih **Semua file** di samping **Permintaan tulis aplikasi teratas** untuk membuka tampilan analisis file yang sama
di seluruh disk yang dipantau. Semua disk dipilih setiap kali tampilan dibuka. Gunakan kotak centang
disk untuk mempertahankan satu disk atau kombinasi disk mana pun, dan gunakan **Pilih semua** untuk memulihkan
tampilan lengkap. Jalur file dicatat menurut huruf drive, sehingga setiap huruf ditawarkan di bawah drive
yang saat ini memilikinya; drive yang tidak lagi tersambung hanya muncul jika tidak ada drive tersambung yang menggunakan
hurufnya.

Baris file, donat porsi proses, linimasa tulis, ringkasan jenis file, total, dan teks cakupan semuanya
diperbarui dari pilihan disk yang sama. Baris agregat menyertakan nama proses dan volume disk sehingga
penulis dan tujuannya tetap terlihat. Keanggotaan disk berasal dari jalur huruf drive
yang dinormalisasi; jalur jaringan, jalur yang tidak terpasang, dan catatan agregat yang tidak dapat ditetapkan ke disk
fisik tidak disertakan dalam tampilan ini.

Tampilan ini awalnya hanya mengueri dan merender sejumlah **Baris yang dimuat per halaman** yang dikonfigurasi. Pilih
**Tampilkan lebih banyak** untuk menambahkan halaman berperingkat berikutnya tanpa membangun ulang baris yang sudah ada di layar.
Footer melaporkan berapa banyak baris yang dimuat dan apakah masih ada lagi. Mengubah filter disk
atau rentang waktu mengatur ulang daftar ke halaman pertamanya. Total proses dan linimasa tetap diagregasi
untuk seluruh rentang waktu yang dipilih; ringkasan jenis file menggambarkan baris yang sudah dimuat.

### Analitik dalam rincian per file {#analytics-in-the-per-file-breakdown}

Tombol **Analitik** di header rincian menampilkan atau menyembunyikan pita bagan di atas daftar file:

- **Porsi penulisan per proses** - donat yang menampilkan setiap proses yang menulis selama rentang
  waktu yang dipilih, dengan proses yang Anda buka ditarik keluar dan disorot. Bagian tengahnya menampilkan total, sehingga
  Anda dapat langsung melihat apakah proses ini penulis utama atau hanya penulis kecil.
- **Volume tulis dari waktu ke waktu** - penulisan proses itu sendiri yang dikelompokkan sepanjang rentang waktu (paling banyak 48
  interval). Satu batang tinggi menandakan lonjakan; deretan yang rata menandakan penulisan latar belakang yang berkelanjutan.
  Interval tersibuk disorot.
- **Byte yang ditulis menurut jenis file** - file terlacak yang dikelompokkan menurut ekstensi. Ini menjawab "apakah ini
  log, database, atau file sementara?" tanpa membaca setiap jalur.

### Tindakan baris {#row-actions}

Setiap baris file memiliki empat tindakan di sebelah kanan dan perintah salin yang sama di menu klik kanannya:

| Ikon | Tindakan | Catatan |
|---|---|---|
| Salin | Salin jalur lengkap | Menyalin jalur yang tepat ke papan klip. Juga tersedia sebagai **Salin jalur lengkap** pada klik kanan. |
| Mata | Pantauan langsung | Menampilkan baris baru secara langsung saat ditulis. Dinonaktifkan untuk ekstensi biner. |
| Folder | Buka folder yang memuat file | Membuka File Explorer dengan file tersebut terpilih. Dinonaktifkan untuk jalur yang tidak dapat dijangkau Explorer. |
| Gembok | Cari handle terbuka | Mencantumkan proses yang saat ini membuka file tersebut. |
| Tempat sampah | Hapus | Meminta konfirmasi, lalu melaporkan dengan tepat alasan penghapusan gagal. |

**Pantauan langsung** membuka file dengan akses baca/tulis/hapus bersama, sehingga tidak pernah memblokir proses
yang sedang menulis. Tampilan diisi dengan baris-baris terakhir, lalu diperiksa sekali per detik. *Ikuti* mempertahankan
baris terbaru tetap terlihat dan *Jeda* membekukan tampilan tanpa menghentikan penulis. Jika file
dipotong atau dirotasi, tampilan dimulai ulang dan menyatakannya. File yang ekstensinya ada di daftar biner
tidak dibuka sebagai teks; penampil akan menjelaskan alasannya.

Keamanan pantauan langsung didasarkan pada pekerjaan yang dibatasi, bukan ukuran total file. Pembaca langsung melompat ke akhir file dan
hanya mendekode rentang akhir yang dikonfigurasi, sehingga log berukuran beberapa gigabyte tidak perlu dibaca
seluruhnya. Pengujian terkontrol dengan file sparse dari 1 MiB hingga 8 GiB menunjukkan waktu baca yang praktis konstan
pada rentang 512 KiB (sekitar 1-5 md setelah pemanasan, dengan alokasi terkelola sementara sekitar 3 MiB).
Rentang 4 MiB mengalokasikan sekitar 24 MiB per pembacaan, sehingga 512 KiB tetap menjadi default yang konservatif.
Tampilan memiliki batas teks hasil dekode terpisah sebesar 1 MiB untuk file hasil minifikasi dengan baris yang sangat panjang.

**Hapus** tidak pernah menggunakan Keranjang Sampah. Jika gagal, alasannya diklasifikasikan, bukan ditampilkan
sebagai kesalahan mentah:

| Hasil | Arti |
|---|---|
| Hanya-baca | File memiliki atribut hanya-baca. Hapus atribut tersebut dan coba lagi. |
| Akses ditolak | Masalah izin, kepemilikan, atau hak administrator. |
| Sedang digunakan oleh proses lain | Proses lain memegang handle yang bertentangan. |

Untuk dua kasus terakhir, tombol **Cari penyebab kunci** menjalankan Sysinternals Handle dan menyebutkan
proses yang memegang file beserta PID-nya. Tanpa hak administrator, handle milik akun lain
tidak terlihat, dan aplikasi menyatakannya alih-alih melaporkan "tidak ditemukan apa pun" yang menyesatkan.

### Sysinternals Handle {#sysinternals-handle}

**Lacak handle terbuka** di footer rincian mencantumkan setiap file, kunci registri, dan objek yang sedang
dibuka oleh proses. Fitur ini maupun pencarian kunci per file memerlukan `handle.exe`, yang dicari aplikasi
dengan urutan berikut:

1. Di samping database pemantauan di `%ProgramData%\DiskActivityMonitor`.
2. Direktori mana pun di `PATH`.

Jika tidak ada, aplikasi menjelaskan apa itu Handle dan menawarkan untuk mengunduhnya. Unduhan hanya berasal
dari endpoint HTTPS resmi Sysinternals
(`https://download.sysinternals.com/files/Handle.zip`); pengalihan ke host lain mana pun ditolak,
hanya file executable Handle dan EULA yang diekstrak, dan hasilnya disimpan di samping database.
Tidak ada yang diinstal di seluruh sistem dan hak administrator tidak diperlukan.

Handle hanya mengenumerasi handle milik pengguna lain jika Disk Activity Monitor sendiri berjalan
dengan hak administrator. Setiap pelacakan menyatakan apakah dijalankan dengan hak administrator sehingga hasil kosong tidak pernah disalahartikan.

### Pengaturan pantauan langsung {#live-tail-settings}

| Pengaturan | Default | Arti |
|---|---|---|
| Ekstensi file biner | Default biner, media, arsip, dan database dari Yagu | Ekstensi yang tidak pernah dibuka sebagai teks oleh ikon mata. Dipisahkan dengan titik koma. |
| Baris yang ditampilkan saat dibuka | 200 | Baris akhir yang dimuat saat pantauan langsung dibuka. |
| Baris maksimum dalam buffer | 5000 | Batas jumlah baris yang disimpan, sehingga log yang sibuk tidak dapat bertambah tanpa batas. |
| Maksimum yang didekode per polling (KiB) | 512 | Membatasi setiap pembacaan, berapa pun ukuran total file atau besarnya lonjakan penambahan. |
| Teks maksimum yang ditampilkan (KiB) | 1024 | Membatasi teks hasil dekode yang disimpan bahkan saat baris sangat panjang. |

**Pulihkan ekstensi default** mengembalikan daftar bawaan. Mengosongkan kotak sepenuhnya akan mempertahankan
daftar sebelumnya, alih-alih membuat setiap file dapat dipantau.

### Ukuran database dan pemadatan {#database-size-and-compaction}

Disk Activity Monitor memantau database-nya sendiri dan memperingatkan saat ukurannya melebihi ambang batas.

| Pengaturan | Default | Arti |
|---|---|---|
| Peringatkan di atas (GB) | 1 | Total database, log write-ahead-nya, dan indeks. Atur ke 0 untuk menonaktifkan. |
| Ulangi peringatan setelah (jam) | 12 | Jeda minimum antara peringatan berulang. |

Peringatan tersebut menawarkan **Padatkan sekarang**, yang melakukan checkpoint pada log write-ahead dan menjalankan SQLite
`VACUUM`. Menghapus riwayat yang kedaluwarsa hanya menandai halaman agar dapat digunakan ulang, sehingga database yang telah memangkas banyak
data tetap besar di disk hingga dibangun ulang; pemadatan mengembalikan ruang tersebut. Tidak ada riwayat yang
hilang, tetapi pembangunan ulang memblokir pengumpul sebentar dan dapat memakan waktu beberapa menit untuk file besar.

Jika dasbor diminimalkan, berada di baki, atau tidak sedang difokuskan saat ambang batas terlampaui,
peringatan juga muncul sebagai pemberitahuan Windows dengan tombol **Padatkan sekarang**. Pemadatan selalu
dijalankan di dasbor, bukan di proses pemberitahuan yang berumur pendek. Anda juga dapat memadatkan
kapan saja dari **Pengaturan -> Ukuran database -> Padatkan database sekarang**.

---

## Aturan penangguhan otomatis {#auto-suspend-rules}

Penangguhan otomatis membekukan semua thread dalam proses yang cocok setelah permintaan penulisan logisnya dalam satu jam bergulir melewati ambang batas.

### Membuat aturan {#create-a-rule}

1. Buka Pengaturan.
2. Pilih proses yang sudah terdeteksi oleh pengumpul untuk aturan berbasis nama, atau telusuri ke
  file yang dapat dieksekusi untuk mengikat aturan ke jalur yang persis tersebut.
3. Atur ambang batas GB/jam.
4. Pilih perilaku:
   - **Konfirmasi:** bertanya melalui pemberitahuan toast sebelum menangguhkan.
  - **Otomatis:** menangguhkan aturan berbasis jalur persis secara langsung dan memberi tahu setelahnya. Aturan berbasis nama
    hanya dapat menggunakan konfirmasi.
5. Simpan aturan.

### Menangguhkan dari peringatan {#suspend-from-an-alert}

Peringatan tentang satu proses yang menulis dalam jumlah besar menawarkan tombol **Tangguhkan `<process>`** dan
pemilih **Tangguhkan selama**: 5 menit, 15 menit, 30 menit, 1 jam, atau sampai Anda melanjutkannya.
Nilai yang dipilih sebelumnya berasal dari **Tangguhkan selama (menit)** di Pengaturan dan defaultnya 30
menit; atur ke `0` agar penangguhan berlangsung sampai Anda melanjutkannya. Pemberitahuan toast konfirmasi
yang dimunculkan oleh aturan penangguhan otomatis menawarkan pemilih yang sama.

Saat interval yang dipilih berakhir, aplikasi melanjutkan proses secara otomatis dan menampilkan
pemberitahuan. Penangguhan yang dipilih sebagai "Sampai saya lanjutkan" tidak pernah dilepaskan secara otomatis. Jika suatu
instans tidak dapat dilanjutkan (misalnya akses ditolak), instans tersebut tetap tercantum, pemberitahuan
menyatakannya, dan aplikasi mencoba lagi setiap 5 menit; instans yang sudah dilanjutkan atau sudah berakhir
dikeluarkan dari daftar.

Menangguhkan proses yang sudah ditangguhkan, misalnya dari pemberitahuan lama, tidak
menangguhkannya untuk kedua kalinya: Windows menghitung penangguhan bertingkat, dan satu kali Lanjutkan akan membiarkan
proses tetap beku. Instans baru dari program yang sama ditambahkan ke entri yang ada, dan
entri tersebut menggunakan waktu pelanjutan yang lebih akhir antara waktu saat ini dan waktu yang baru dipilih ("Sampai saya lanjutkan" adalah
yang paling akhir). Aturan penangguhan otomatis tidak pernah mengubah entri yang sudah ada. Proses yang ditangguhkan oleh
alat lain dibiarkan apa adanya dan tidak dicantumkan, sehingga aplikasi tidak pernah melanjutkan penangguhan yang tidak
dibuatnya.

### Melanjutkan proses {#resume-a-process}

Kartu **Proses yang ditangguhkan** di dasbor mencantumkan setiap proses yang ditangguhkan aplikasi ini, baik oleh
aturan penangguhan otomatis maupun oleh Anda. Setiap baris menampilkan asal penangguhan, waktu penangguhan, dan
apakah proses dilanjutkan sesuai jadwal atau menunggu Anda, dengan tombol **Lanjutkan**; **Lanjutkan semua**
melepaskan semuanya sekaligus. Daftar yang sama muncul di bawah Sedang ditangguhkan di Pengaturan, dan
pemberitahuan toast penangguhan memiliki tindakan **Lanjutkan**.

### Catatan keamanan {#safety-notes}

- Aturan yang dibuat dari daftar proses yang pernah terdeteksi mencocokkan nama image file yang dapat dieksekusi dan dapat memengaruhi
  beberapa proses dengan nama tersebut. Aturan hasil penelusuran hanya mencocokkan jalur file yang dapat dieksekusi yang dipilih.
- Tindakan melanjutkan memvalidasi ID proses, waktu pembuatan, dan jalur file executable yang tercatat sehingga
  ID proses yang didaur ulang atau file executable bernama sama tidak dilanjutkan secara tidak sengaja. Proses yang tercatat
  hanya keluar dari daftar setelah dilanjutkan atau terbukti sudah berakhir; proses yang tidak dapat diperiksa
  atau dilanjutkan tetap tercantum.
- Jika catatan penangguhan yang lama atau rusak tidak memiliki identitas yang tepat, pelanjutan gagal secara aman dan mempertahankan
  catatan tersebut alih-alih memilih proses berdasarkan nama.
- Jika aplikasi menangguhkan proses tetapi tidak dapat menyimpannya ke database, aplikasi melanjutkan proses
  kembali dan menyatakannya dalam pemberitahuan. Aturan penangguhan otomatis yang upayanya gagal dengan cara ini, atau ditolak (misalnya akses ditolak), menunggu 5 menit sebelum mencoba proses tersebut lagi. Jika aplikasi juga tidak dapat melanjutkannya, pemberitahuan mencantumkan
  ID proses; lanjutkan di Monitor Sumber Daya (klik kanan > Lanjutkan Proses) atau mulai ulang prosesnya.
- Menangguhkan proses sistem, keamanan, penyimpanan, atau shell dapat membuat Windows tidak stabil atau mengganggu operasi data.
- Aplikasi baki dapat mengendalikan proses biasa milik pengguna saat ini. Proses dengan hak administrator atau milik pengguna lain mungkin memerlukan instans baki dengan hak administrator.
- Utamakan mode Konfirmasi hingga suatu aturan telah divalidasi.

---

## Bahasa {#language}

Disk Activity Monitor tersedia dalam bahasa Inggris, Tionghoa (Sederhana), Hindi, Spanyol, Arab, Prancis, Bengali, Portugis, Rusia, dan Indonesia - sepuluh bahasa dengan jumlah penutur terbanyak. Dasbor, menu baki, pemberitahuan, peringatan, baris perintah `dam`, penginstal, dan panduan ini semuanya diterjemahkan. Terjemahan dibuat dengan bantuan mesin; laporkan masalah kata-kata sebagai issue GitHub.

- **Default:** aplikasi mengikuti bahasa tampilan Windows Anda. Jika Windows menggunakan bahasa yang tidak ada dalam daftar, aplikasi menggunakan bahasa Inggris. Varian regional dipetakan ke bahasanya, sehingga Prancis (Kanada) menggunakan bahasa Prancis dan Portugis (Portugal) menggunakan bahasa Portugis.
- **Memilih bahasa:** buka **Pengaturan -> Bahasa** dan pilih salah satu. Perubahan langsung diterapkan ke dasbor yang terbuka, menu baki, dan pemberitahuan berikutnya, serta disimpan untuk akun Windows Anda. Pilih **Bahasa tampilan Windows** untuk kembali mengikuti Windows.
- **Kanan-ke-kiri:** dalam bahasa Arab, tata letak dasbor dicerminkan. Bagan tetap menggunakan sumbu waktu kiri-ke-kanan, dan jalur file tetap kiri-ke-kanan.
- **Peringatan:** layanan pengumpul menulis teks setiap peringatan saat memunculkan peringatan tersebut. Peringatan yang dimunculkan setelah Anda mengubah bahasa menggunakan bahasa baru; peringatan yang sudah tercatat tetap dalam bahasa saat ditulis. Jika ada beberapa pengguna Windows, layanan menggunakan bahasa pengguna yang dasbornya paling akhir dimulai atau beralih bahasa.
- **Baris perintah:** `dam` menggunakan pilihan yang Anda simpan, atau bahasa Windows jika Anda belum memilih. Atur variabel lingkungan `DAM_LANGUAGE` ke kode bahasa (`en`, `zh-Hans`, `hi`, `es`, `ar`, `fr`, `bn`, `pt`, `ru`, `id`) untuk menggantinya dalam satu shell, misalnya `$env:DAM_LANGUAGE = 'en'`. Nama perintah, opsi, dan output JSON tidak pernah diterjemahkan.
- **Penginstal:** penyiapan memilih bahasa tampilan Windows secara otomatis dan hanya bertanya jika tidak dapat mencocokkannya.
- **Angka dan tanggal** mengikuti pengaturan wilayah Windows Anda dalam setiap bahasa.

---

## Referensi pengaturan {#settings-reference}

Pengaturan pengumpul untuk seluruh mesin disimpan di `%ProgramData%\DiskActivityMonitor\config.json`. Layanan memantau file ini dan memuat ulang perubahan yang valid. File yang formatnya salah dan file yang lebih besar dari 1 MiB diabaikan, sehingga pengaturan terakhir yang diketahui baik tetap dipertahankan.

| Pengaturan | Default | Arti |
|---|---:|---|
| `sampleIntervalSeconds` | `5` | Interval pengambilan sampel disk fisik. |
| `dashboardRefreshSeconds` | `15` | Interval penyegaran dasbor. |
| `retentionDays` | `365` | Usia saat sampel menit dan riwayat peringatan dipangkas. |
| `processMinMbPerMinute` | `0.5` | Batas derau proses, dalam MB desimal per menit. |
| `ssdWarnGbPerHour` | `10` | Ambang batas peringatan SSD satu jam, dalam GB desimal. |
| `ssdWarnGbPerDay` | `100` | Ambang batas peringatan SSD 24 jam, dalam GB desimal. |
| `ssdCriticalGbPerDay` | `250` | Ambang batas kritis SSD 24 jam, dalam GB desimal. |
| `processWarnGbPerHour` | `5` | Ambang batas penulisan logis satu proses, dalam GB desimal. |
| `allProcessesWarnGbPerHour` | `20` | Ambang batas penulisan logis gabungan, dalam GB desimal. |
| `alertCooldownMinutes` | `5` | Interval pengulangan minimum untuk satu aturan/cakupan. |
| `enableControllerErrorAlerts` | `true` | Pantau penyedia `disk` di log System, peristiwa 11. |
| `controllerErrorWindowDays` | `14` | Rentang agregasi peristiwa 11. |
| `controllerErrorWarnCount` | `3` | Jumlah kesalahan pengontrol untuk peringatan. |
| `controllerErrorCriticalCount` | `10` | Jumlah kesalahan pengontrol untuk tingkat kritis. |
| `defaultSsdTbw` | `150` | Batas bawah perkiraan yang digunakan saat TBW tidak diketahui. |
| `defaultSsdTbwUpper` | `600` | Batas atas perkiraan yang digunakan saat TBW tidak diketahui. |
| `diskTbwRatings` | kosong | Nilai TBW bawah/tepat per disk. |
| `diskTbwRatingsUpper` | kosong | Nilai TBW atas per disk. |
| `defaultEnduranceAlert` | 1 tahun / 20% / 80% | Profil global: perkiraan waktu hingga batas ketahanan, sisa ketahanan yang dilaporkan SMART, dan penulisan seumur pakai sebagai porsi dari nilai TBW (`enableTbwConsumed`, `tbwConsumedPercent`). |
| `diskEnduranceAlertOverrides` | kosong | Profil lengkap per disk yang menggantikan kondisi ketahanan global. |
| `diskMonitoring` | kosong | Drive mana yang dipantau: `true` atau `false` menurut ID drive. Untuk drive lain, jenisnya yang menentukan. Lihat [Drive yang dipantau](#monitored-drives). |
| `diskIdentities` | kosong | Ditulis saat pengaturan per drive atau drive tooltip baki disimpan: drive fisik milik setiap ID disk, sehingga database pemantauan baru memberikan ID yang sama kepada drive tersebut. Bidang yang tidak ada pada penyimpanan berikutnya dipertahankan dari catatan sebelumnya. |
| `highCoveragePercent` | `90` | Cakupan pemantauan minimum yang diperlukan untuk klaim laju kalender dan proyeksi ketahanan. |
| `enduranceCoverageWindowDays` | `7` | Rentang riwayat bergulir yang digunakan untuk memvalidasi proyeksi ketahanan (1-365 hari). |
| `trackFileTargets` | `true` | Sakelar utama untuk atribusi per file. |
| `fileTargetsPerProcessPerMinute` | `15` | File tersibuk yang disimpan per proses per menit. |
| `fileTargetMinKbPerMinute` | `64` | Batas ukuran minimum per file, dalam KB desimal, agar satu menit disimpan. |
| `fileTargetRetentionDays` | `30` | Usia saat baris per file dipangkas (1-365). |
| `fileTargetTrackingLimit` | `20000` | Jumlah file berbeda yang dilacak di memori di antara sampel. |
| `fileTargetPageSize` | `100` | Baris yang ditambahkan per halaman dalam aktivitas file semua disk (25-1000). |
| `databaseSizeWarnGb` | `1` | Peringatkan saat database, WAL, dan indeks secara bersama-sama melebihi sekian GB desimal. `0` menonaktifkan. |
| `databaseSizeAlertCooldownHours` | `12` | Jeda minimum antara peringatan ukuran database yang berulang. |
| `alertLanguage` | Windows | Kode bahasa yang digunakan pengumpul untuk menulis teks peringatan baru. Dasbor mengaturnya ke bahasa yang dipilih penggunanya; kosong berarti bahasa tampilan Windows milik akun layanan. |
| `binaryExtensions` | lihat di bawah | Ekstensi yang tidak pernah dibuka sebagai teks oleh pantauan langsung. |
| `tailInitialLines` | `200` | Baris akhir yang dimuat saat pantauan langsung dibuka. |
| `tailMaxLines` | `5000` | Jumlah baris maksimum yang disimpan pantauan langsung. |
| `tailMaxReadKb` | `512` | KiB maksimum yang didekode oleh satu pembacaan awal atau inkremental. |
| `tailMaxBufferKb` | `1024` | Perkiraan KiB maksimum teks UTF-16 hasil dekode yang disimpan di penampil. |
| `liveGraphRetentionMinutes` | `15` | Sampel disk fisik terperinci yang disimpan untuk grafik langsung (1-120). |

`binaryExtensions` adalah daftar yang dipisahkan titik koma dan diisi dari default ekstensi biner, lewati, dan arsip
milik Yagu, sehingga file executable, media, font, dokumen, database, dump, dan arsip semuanya
dikecualikan dari pantauan langsung. Edit daftar ini di **Pengaturan -> Pantauan file langsung**, tempat **Pulihkan ekstensi
default** mengembalikan daftar bawaan.

Utamakan dasbor atau CLI daripada mengedit secara manual. Jika mengedit JSON secara manual, pertahankan sintaks JSON yang valid dan pertahankan jenis numerik/boolean.

Perilaku sesi dan preferensi penggunaan jaringan disimpan per pengguna Windows di `%LOCALAPPDATA%\DiskActivityMonitor\user-settings.json`.

| Pengaturan | Default | Arti |
|---|---:|---|
| `enableNotifications` | `true` | Tampilkan pemberitahuan desktop peringatan untuk pengguna ini. |
| `enableTbwWebLookup` | `true` | Aktifkan pencarian nilai TBW di web untuk pengguna ini. |
| `suppressTbwOnlineSetupPrompt` | `false` | Sembunyikan prompt startup pencarian terpandu untuk pengguna ini. |
| `webSearchProvider` | `serper` | Backend `serper` atau `google` milik pengguna ini. |
| `tbwLookupMethod` | `FoundryLocal` | Verifikasi `FoundryLocal` atau penguraian terbatas `SerperOnly`. |
| `tbwLookupModel` | otomatis | Pengganti model Foundry Local per pengguna yang opsional. |
| `autoSuspendRules` | kosong | Aturan yang diizinkan menangguhkan proses dalam sesi pengguna ini. |
| `chartColors` | kosong | Pengganti warna per bagan, per disk/metrik dalam format `#RRGGBB`. |
| `collapsedPanels` | kosong | ID panel dasbor/pengaturan yang diciutkan pengguna ini. |
| `trayDiskId` | otomatis | Drive yang penulisan hari ininya ditampilkan di tooltip baki; kosong berarti SSD tempat Windows terinstal. |
| `trayDiskIdentity` | kosong | Nomor seri, id unik, ukuran, dan model drive tersebut saat dipilih; pilihan diabaikan jika drive yang kini tercatat di bawah `trayDiskId` bertentangan dengannya. |
| `language` | Windows | Kode bahasa dasbor dan CLI pengguna ini (`en`, `zh-Hans`, `hi`, `es`, `ar`, `fr`, `bn`, `pt`, `ru`, `id`); kosong berarti mengikuti bahasa tampilan Windows. |

Pada peluncuran pertama setelah memutakhirkan dari versi dengan pengaturan seluruh mesin, preferensi pemberitahuan dan pencarian online disalin ke file pengguna saat ini. Aturan penangguhan otomatis lama tidak diimpor; buat ulang aturan tersebut dengan sengaja di dasbor setiap pengguna.

---

## Panduan baris perintah {#command-line-guide}

Gunakan skrip pembantu repositori selama pengembangan:

```powershell
.\dam.ps1 <command> [options]
```

Build yang terinstal atau dipublikasikan dapat memanggil `dam.exe` secara langsung.

### Status dan inventaris {#status-and-inventory}

```powershell
.\dam.ps1 status
.\dam.ps1 disks
.\dam.ps1 summary --all
.\dam.ps1 summary --disk 0
.\dam.ps1 disks exclude 1
.\dam.ps1 disks include 1
```

`--disk` menggunakan kolom **ID** dari `dam disks`. ID tersebut tetap melekat pada drive fisik, sehingga setelah
drive ditambahkan, dilepas, atau dinomori ulang, ID tersebut dapat berbeda dari nomor disk Windows drive saat
ini. Drive yang tidak lagi tersambung dicantumkan sebagai **tidak tersambung**.

`dam disks include` [memantau](#monitored-drives) drive dengan ID yang diberikan, misalnya hard disk, dan
`dam disks exclude` berhenti memantaunya. Drive yang dikecualikan dicantumkan sebagai **tidak dipantau**.

`dam status` juga menampilkan **Pelacakan proses**: apakah pengumpul mengaitkan I/O dengan proses melalui
ETW atau melalui penghitung cadangan Win32, dan sejak kapan. Setelah sesi ETW berhenti dengan sendirinya,
**Gangguan terakhir** menyatakan alasannya dan apakah ETW dimulai ulang atau pengumpul beralih ke
penghitung cadangan.

### Aktivitas proses {#process-activity}

```powershell
.\dam.ps1 top --minutes 60 --count 15
.\dam.ps1 process Code
.\dam.ps1 trends --range hour --count 24 --disk 0
```

Beri tanda kutip pada nama proses yang mengandung spasi.

### Ketahanan {#endurance}

```powershell
.\dam.ps1 endurance --all
.\dam.ps1 endurance --disk 0
```

### Peringatan {#alerts}

```powershell
# Outstanding/non-dismissed alerts
.\dam.ps1 alerts

# Include acknowledged/dismissed alerts
.\dam.ps1 alerts --all --count 100 --full

# Acknowledge/dismiss selected records
.\dam.ps1 ack 120 121

# Acknowledge all records
.\dam.ps1 ack --all
```

CLI mempertahankan istilah historis **konfirmasi** (acknowledge, perintah `ack`) untuk status database yang digunakan oleh pengabaian di dasbor.

### Penundaan {#snooze}

```powershell
.\dam.ps1 snooze list
.\dam.ps1 snooze process Code 1h
.\dam.ps1 snooze all 30m
.\dam.ps1 snooze clear Code
.\dam.ps1 snooze clear --global
.\dam.ps1 snooze clear --all
```

Contoh durasi: `30m`, `1h`, `1d`, `1w`.

### Konfigurasi {#configuration}

```powershell
.\dam.ps1 config get
.\dam.ps1 config get ssdWarnGbPerHour
.\dam.ps1 config set ssdWarnGbPerHour 20
```

Ubah preferensi pemberitahuan, pencarian online, dan penangguhan otomatis di dasbor; preferensi tersebut bukan pengaturan CLI seluruh mesin.

### Dasbor terminal langsung {#live-terminal-dashboard}

```powershell
.\dam.ps1 watch --interval 5
```

Tekan `Ctrl+C` untuk berhenti memantau.

---

## File, privasi, dan pencadangan {#files-privacy-and-backup}

### File seluruh mesin {#machine-wide-files}

`%ProgramData%\DiskActivityMonitor\`

| File | Tujuan |
|---|---|
| `diskactivity.db` | Database SQLite yang berisi disk, agregat per menit, peringatan, penundaan, dan status proses yang ditangguhkan. |
| `diskactivity.db-wal` / `diskactivity.db-shm` | File pendukung WAL SQLite yang mungkin ada saat proses sedang aktif. |
| `config.json` | Konfigurasi seluruh mesin. |
| `toast-error.log` | Kesalahan baki/toast yang dicatat sebisa mungkin, hanya dibuat jika diperlukan. |
| `logs\` | Direktori log aplikasi yang dicadangkan. |

### File per pengguna {#per-user-files}

| File | Tujuan |
|---|---|
| `%LOCALAPPDATA%\DiskActivityMonitor\user-settings.json` | Preferensi pemberitahuan, pencarian, dan penangguhan otomatis per pengguna. |
| `%LOCALAPPDATA%\DiskActivityMonitor\ai-secrets.json` | Nilai kunci API yang dilindungi DPAPI dan pengidentifikasi Google CSE yang tidak rahasia. |

Penginstal mengunci biner layanan ke direktori Program Files yang diharapkan. Penginstal membuka direktori dengan handle tanpa-ikuti (no-follow), menolak titik reparse berdasarkan metadata handle, mempertahankan identitas direktori sambil menerapkan kepemilikan dan ACL yang dilindungi, dan memberi pengguna standar akses baca/jalankan hanya ke kode layanan. Penginstalan dan pencopotan instalan hanya menghentikan file executable baki di jalur yang persis tersebut. Permintaan Foundry Local hanya menerima endpoint loopback dan tidak mengikuti pengalihan HTTP atau menggunakan proxy sistem. Permintaan pencarian yang menggunakan kredensial juga menolak pengalihan sehingga header kunci API tidak dapat berpindah ke origin lain. Database `%ProgramData%` bersama dan konfigurasi mesin tetap mendukung penulisan dari baki/CLI dan bukan batas yang dapat mendeteksi perusakan di antara akun lokal yang saling tidak tepercaya: pengguna lokal lain dapat mengubah telemetri atau menolak layanan, tetapi tidak dapat mengubah kode layanan yang dilindungi atau membaca rahasia DPAPI milik pengguna lain. Karena itu, preferensi kontrol proses dan penggunaan jaringan yang sensitif terhadap keamanan hanya disimpan di file per pengguna.

### Pencadangan {#backup}

Untuk salinan database yang konsisten:

1. Hentikan layanan `DiskActivityMonitor`.
2. Keluar dari aplikasi baki.
3. Salin seluruh direktori `%ProgramData%\DiskActivityMonitor`.
4. Mulai layanan dan baki lagi.

Cadangkan juga file pengaturan dan rahasia per pengguna jika preferensi tersebut perlu dipindahkan bersama akun Windows yang sama. Kunci yang dilindungi DPAPI umumnya tidak dapat dipindahkan ke akun Windows lain; masukkan ulang kunci tersebut di sana.

---

## Pemecahan masalah {#troubleshooting}

### Dasbor menyatakan tidak ada disk yang terdeteksi {#dashboard-says-no-disks-are-detected}

- Pastikan layanan sedang berjalan:

  ```powershell
  Get-Service DiskActivityMonitor
  ```

- Buka `%ProgramData%\DiskActivityMonitor` dan pastikan `diskactivity.db` ada.
- Tunggu setidaknya satu interval pengambilan sampel.
- Mulai ulang layanan jika perangkat keras penyimpanan ditambahkan atau dilepas dan tidak muncul setelah pemindaian ulang.

### Bagan kosong {#charts-are-empty}

Bucket satu menit memerlukan waktu untuk terkumpul. Tunggu beberapa menit, pilih disk yang diharapkan, dan gunakan Segarkan. Verifikasi status layanan dengan `dam status`.

### Cakupan satu drive rendah padahal layanan sedang berjalan {#one-drives-coverage-is-low-while-the-service-is-running}

Layanan tidak dapat membaca penghitung kinerja `PhysicalDisk` drive tersebut selama sebagian
periode, sehingga menit-menit tersebut tidak dihitung dalam cakupan dan laju tulis drive. Cari di log peristiwa
Application Windows peringatan dari sumber **DiskActivityMonitor.Service** yang menyebutkan
drive dan kesalahan penghitungnya. Jika penghitung tetap rusak, membangunnya ulang (`lodctr /R` dari prompt
dengan hak administrator) dan memulai ulang layanan dapat memulihkan pembacaan.

### Total proses tidak ada atau tinggi secara tidak terduga {#process-totals-are-absent-or-unexpectedly-high}

- Instal/jalankan pengumpul sebagai layanan Windows untuk akses ETW dengan hak administrator.
- Jika ETW tidak tersedia, penghitung cadangan mencakup handle non-file seperti pipe dan perangkat.
- Jalankan `dam status` dan periksa **Pelacakan proses**: jika yang disebutkan adalah penghitung Win32 setelah peringatan
  **Pelacakan penulisan proses beralih ke penghitung Win32**, mulai ulang layanan untuk kembali ke ETW.
- Total proses adalah permintaan logis, bukan penulisan disk fisik.

### Data SMART tidak tersedia {#smart-data-is-unavailable}

- Pastikan layanan berjalan dengan hak administrator/LocalSystem.
- Lapisan USB, RAID, Ruang Penyimpanan, dan disk virtual dapat menyembunyikan data SMART.
- Coba sambungan penyimpanan langsung jika memungkinkan.
- Anggap Terbatas/Tidak tersedia sebagai bukti yang hilang, bukan hasil yang sehat.

### Peringatan kesalahan pengontrol menyebutkan volume yang salah {#controller-error-alert-names-the-wrong-volume}

Catatan peristiwa 11 Windows mengidentifikasi `HarddiskN`. Nomor disk lepasan/USB dapat berubah setelah disambungkan ulang. Peringatan mempertahankan jalur perangkat dari peristiwa aslinya tetapi menampilkan pemetaan volume **saat ini**, dan **Jalankan pemindaian SMART langsung** memindai drive yang saat ini tersambung pada nomor tersebut. Verifikasi nomor disk dan stempel waktu peristiwa sebelum bertindak.

### Pencarian TBW online tidak dapat berjalan {#online-tbw-lookup-cannot-run}

Periksa:

1. **Cari nilai TBW setiap SSD di web saat aplikasi dimulai** dipilih di pengaturan dasbor pengguna ini.
2. Penyedia yang dipilih adalah **serper** untuk penyiapan baru.
3. Kunci Serper disimpan di penyiapan terpandu atau `SERPER_API_KEY` sudah diatur.
4. Untuk **Verifikasi Foundry Local**, Foundry Local dan model yang sesuai sudah terinstal. Jika Foundry
  tidak ada, gunakan **Instal Foundry Local** di jendela pencarian; ini memerlukan Windows Package Manager (`winget`).
5. Untuk **Penguraian bukti khusus Serper**, backend dikunci ke Serper; Foundry dan model lokal tidak diperlukan.
6. Akses internet mengizinkan API pencarian yang dipilih.

Jika tidak ditemukan hasil yang terverifikasi, jangan berasumsi nilai model terdekat berlaku. Masukkan nilai pabrikan secara manual jika diketahui.

### Pemberitahuan tidak muncul {#notifications-do-not-appear}

- Pastikan pemberitahuan diaktifkan di pengaturan dasbor pengguna ini.
- Periksa pengaturan pemberitahuan Windows dan Bantuan Fokus/Jangan Ganggu.
- Pastikan aplikasi baki sedang berjalan.
- Periksa `%ProgramData%\DiskActivityMonitor\toast-error.log` jika ada.

### Penangguhan otomatis melaporkan akses ditolak {#auto-suspend-reports-access-denied}

Target kemungkinan berjalan dengan hak administrator atau di bawah akun lain. Jalankan baki dengan hak administrator hanya jika kontrol proses diperlukan dan dampak keamanannya sudah dipahami.

### Database sibuk atau WAL berukuran besar {#database-is-busy-or-wal-is-large}

Mode WAL SQLite memungkinkan layanan dan baki berbagi data. Pengumpul melakukan checkpoint secara berkala dan saat dimatikan. Tutup pembaca dan mulai ulang layanan agar checkpoint bersih dapat dilakukan. Jangan hanya menghapus WAL saat proses sedang menggunakan database.

### Diagnostik layanan {#service-diagnostics}

Pemeriksaan yang berguna:

```powershell
Get-Service DiskActivityMonitor
sc.exe query DiskActivityMonitor
.\dam.ps1 status
Get-WinEvent -LogName System -MaxEvents 100 |
  Where-Object ProviderName -eq 'disk'
```

Saat dijalankan secara interaktif, pengumpul menulis log terstruktur ke konsolnya. Sebagai Layanan Windows, pesan hosting/siklus hidup juga dapat diperiksa melalui Penampil Peristiwa Windows jika tersedia.

---

## Copot instalan dan atur ulang {#uninstall-and-reset}

### Program pencopot instalan bawaan paket {#packaged-uninstaller}

Program pencopot instalan bawaan paket menanyakan apakah pengaturan akan dipertahankan untuk penginstalan ulang di masa mendatang. Memilih untuk tidak
mempertahankannya akan menghapus `config.json` mesin dan `user-settings.json` milik akun Windows yang menjalankannya;
riwayat pemantauan dan kunci API yang dilindungi DPAPI tetap ada. Penginstal berikutnya mendeteksi pengaturan
mesin atau akun saat ini yang dipertahankan dan menanyakan apakah akan menggunakannya kembali. Nilai yang ada
dipertahankan, sedangkan pengaturan yang diperkenalkan oleh versi yang lebih baru menerima default saat ini.

### Copot instalan dengan skrip {#scripted-uninstall}

Jalankan dengan hak administrator:

```powershell
.\scripts\uninstall.ps1
```

Skrip ini menghapus layanan dan pintasan Startup serta menghentikan baki. Skrip ini sengaja membiarkan riwayat pemantauan dan pengaturan.

### Hapus semua data {#remove-all-data}

Setelah mencopot instalan dan memastikan proses layanan/baki telah berhenti, hapus:

- `%ProgramData%\DiskActivityMonitor`
- `%LOCALAPPDATA%\DiskActivityMonitor` untuk setiap pengguna yang rahasia pencariannya perlu dihapus

Menghapus direktori data akan menghapus riwayat, peringatan, penundaan, konfigurasi, dan status penangguhan yang tersimpan secara permanen.

---

## Alur kerja pengembang dan rilis {#developer-and-release-workflows}

### Build dan pengujian {#build-and-test}

```powershell
dotnet build .\DiskActivityMonitor.slnx -c Release
dotnet test .\tests\DiskActivityMonitor.Tests\DiskActivityMonitor.Tests.csproj -c Release
```

### Build penginstal {#build-installers}

Build x64 dan x86 dengan satu versi dan ringkasan gabungan:

```powershell
.\scripts\build-all-installers.ps1 -Version 1.5.0
```

Setiap eksekusi non-pratinjau terlebih dahulu membangun seluruh solusi lalu menjalankan seluruh rangkaian pengujian.
Alur kerja berhenti sebelum perencanaan Git, publikasi, atau kompilasi penginstal jika salah satu langkah gagal.

Pratinjau tanpa mengubah file:

```powershell
.\scripts\build-all-installers.ps1 -Version 1.5.0 -WhatIf
```

Build arsitektur yang dipilih:

```powershell
.\scripts\build-all-installers.ps1 -Variant x64 -Version 1.5.0
```

### Commit, push, dan rilis {#commit-push-and-release}

```powershell
.\scripts\build-all-installers.ps1 -Version 1.5.0 -Commit
.\scripts\build-all-installers.ps1 -Push
```

`-Commit` dan `-Push` mencoba membuat commit terfokus per area fungsional. Skrip mempertahankan perubahan apa pun
yang sudah di-stage sebagai commit pertama, lalu mengelompokkan perubahan yang tersisa per file utuh. Skrip tidak pernah
membuat hunk sebagian file secara otomatis. Kemungkinan penggantian nama atau ekspansi jalur lain yang ambigu
disatukan dalam satu commit rilis sisa.

Dengan `-Push`, menghilangkan `-Version` akan menaikkan nomor patch dari tag lokal stabil terbaru,
tag origin, atau rilis GitHub, termasuk draf (misalnya, `v1.5.0` menjadi `v1.5.1`). Berikan
`-Version` untuk mengganti pilihan tersebut. Skrip kemudian menanyakan apakah rilis GitHub harus berupa:

- **Draf:** diunggah untuk ditinjau tanpa publikasi resmi.
- **Dipublikasikan:** dipublikasikan secara resmi dan ditandai sebagai terbaru.

Untuk operasi tanpa pengawasan:

```powershell
.\scripts\build-all-installers.ps1 -Push -ReleaseMode Draft
.\scripts\build-all-installers.ps1 -Push -ReleaseMode Published
.\scripts\build-all-installers.ps1 -Push -SkipRelease
```

Builder tingkat rendah tetap tersedia di `installer\build-installer.ps1` untuk pengemasan x64/x86 secara langsung.

### Memublikasikan situs unduhan terautentikasi {#publish-the-authenticated-download-site}

Alur kerja publikasi Azure terpisah dari GitHub Releases:

```powershell
.\scripts\publish-to-azure.ps1 -Version 1.5.0
```

Alur kerja ini membangun penginstal x64/x86, membuat ZIP portabel x64, mengunggah artefak, dan secara cermat hanya memperbarui kartu Disk Activity Monitor di situs statis yang sudah ada.
