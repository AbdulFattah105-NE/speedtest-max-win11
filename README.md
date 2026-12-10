# SpeedTest Max — Wi-Fi Telemetry & Booster (Windows Only)

Aplikasi desktop **Speedtest multi-stream + Live Network Monitor ala Windows 11 Task Manager** berbasis **C# WPF**. Dikompilasi *in-memory* dari file lokal `src/` melalui Windows PowerShell 5.1 sehingga **ramah Windows Smart App Control** (tanpa file `.exe` tidak bertanda tangan).

> **Kompatibilitas OS:** **Hanya Windows 10 & Windows 11 (64-bit / x64)** — membutuhkan `.NET Framework 4.6.2+` & `Windows PowerShell 5.1` (bawaan Windows). **Tidak mendukung** macOS, Linux, Android, atau iOS.

## Fitur Utama (6 Tab)

1. **SpeedTest Max**
   - Uji kecepatan *multi-stream* (**1 / 4 / 8 / 12 / 16 stream**) dengan **auto-fallback Multi-CDN** (*Cloudflare Edge, Hetzner Singapore, Vultr Singapore, OVH Global, Hetzner US*) untuk menghindari `HTTP 429` pada IP CGNAT.
   - **8 opsi durasi:** `8s`, `10s`, `16s`, `1 Menit`, `5 Menit`, `10 Menit`, `30 Menit`, dan **`∞ No Limit (Terus)`** (dilengkapi *sliding window* grafik 240 titik, cegah *auto-sleep* saat tes berjalan, dan konfirmasi kuota).
   - **Speedometer radial + kotak `MB/s` berdampingan + toggle `[ Mbps (mb) | MB/s (MB) ]`** (termasuk estimasi waktu unduh 1 GB) & **grafik grid real-time ala Task Manager**.
   - **3 kartu bawah:** Kuota Terpakai (tes & sesi), Kuota Upload (`%` porsi & sesi), dan **Info Latensi / Grade Bufferbloat (`A+`–`F`)** beserta badge kelayakan (*Browsing, Video Call, Streaming, Gaming*).
2. **Live Monitor** — grafik 60 detik *Receive (solid cyan)* & *Send (putus-putus ungu)*, toggle `Mbps / MB/s`, kartu *sparkline* adapter, bar sinyal 5 tingkat, SSID, Band/Channel, Radio (`802.11n/ac/ax`), Link Speed, IPv4, Gateway, DNS, & MAC.
3. **Ping & Wi-Fi Scan** — grafik latensi *real-time* (`1.1.1.1`, `8.8.8.8`, `Gateway`, custom host) + pemindai access point Wi-Fi sekitar.
4. **Traceroute** — lacak jalur hop *real-time* via ICMP `TTL` (`15 / 30 / 40 hop`), 3 probe RTT/hop, *reverse DNS* opsional, grafik latensi per hop, deteksi *bottleneck*, & **Copy Hasil**.
5. **Geber Wi-Fi *(Optimizer Aman Windows)*** — perintah resmi Windows yang bisa dikembalikan ke default (`Flush DNS`, `Wi-Fi Power Mode -> Max Performance AC/DC`, `TCP Auto-Tuning & RSS`, Quick DNS Switcher `1.1.1.1` / `8.8.8.8` / `9.9.9.9` / `AdGuard` / `Reset DHCP`, `Renew IP`). *Tidak membobol limit ISP/router.*
6. **Riwayat Tes** — tersimpan lokal di `%LocalAppData%\SpeedTestMax` (lengkap kolom `Mbps` & `MB/s`, rekor tercepat, & export CSV).

## Cara Unduh & Menjalankan

### Cara 1 — Download ZIP (paling mudah)
1. Klik **`<> Code`** → **`Download ZIP`** (atau [unduh langsung ZIP `main`](https://github.com/AbdulFattah105-NE/speedtest-max-win11/archive/refs/heads/main.zip)).
2. **Ekstrak** file ZIP (`Extract All...`) — jangan dijalankan dari dalam ZIP dan jangan memisahkan folder `src/`.
3. **Ekstrak** file ZIP (`Extract All...`) — **jangan** dijalankan langsung dari dalam ZIP dan **jangan** memisahkan folder `src/`.
4. Buka folder hasil ekstrak, lalu klik dua kali **`Buka-SpeedTest-Max`** (*Windows Batch File*, ikon roda gigi).
   - **Tunggu ~1–2 detik** saat pertama dibuka (aplikasi dikompilasi dulu di memori).
   - *(Jika muncul Windows SmartScreen, klik **More info** → **Run anyway**.)*
   - *(Disarankan di Windows 11: sebelum ekstrak, klik kanan file `.zip` → **Properties** → centang **Unblock** → **Apply** → **OK**.)*
   - *(Klik dua kali **`Buat-Shortcut`** sekali jika ingin membuat shortcut ikon **`SpeedTest Max`** otomatis di PC kamu.)*

> **Jika file `.bat` tetap diblokir Smart App Control / antivirus:** klik kanan area kosong di dalam folder hasil ekstrak → **Open in Terminal**, lalu jalankan:
> ```powershell
> powershell.exe -STA -NoProfile -ExecutionPolicy Bypass -File .\SpeedTestMax.ps1
> ```

### Cara 2 — Git Clone
```powershell
git clone https://github.com/AbdulFattah105-NE/speedtest-max-win11.git
cd speedtest-max-win11
.\Buka-SpeedTest-Max.bat
```

### Membuat Shortcut Lokal (`.lnk`) & Validasi Build
```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

## Keamanan & Fair Use

- **100% transparan & lokal:** hanya mengompilasi file `src/*.cs` lokal di memori — **tidak** mengunduh/menjalankan skrip jarak jauh dan **tidak** mengirim data telemetry ke server pihak ketiga.
- **Semua endpoint speedtest & IP publik memakai HTTPS (TLS 1.2/1.3)** tanpa menonaktifkan validasi sertifikat server.
- **Proteksi input:** validasi ketat IPv4 DNS & sanitasi nama adapter sebelum memanggil `netsh.exe` (`UseShellExecute = false`, tanpa `cmd.exe`), serta proteksi **CSV Formula Injection (`CWE-1236`)** saat export riwayat.
- **Hak akses minimal:** berjalan sebagai pengguna standar; mode Administrator hanya diminta opsional saat mengubah DNS atau pengaturan TCP global.
- **Privasi lokal:** riwayat tes hanya disimpan di `%LocalAppData%\SpeedTestMax\speedtest_history.tsv`.
- **Fair Use:** gunakan mode durasi panjang (`10–30 Menit` / `No Limit`) secara bijak untuk pengujian jaringan pribadi (terutama perhatikan kuota pada hotspot seluler & *backoff* rate limit server publik).
