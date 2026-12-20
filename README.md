# Eldig_Microfluid_Biosensor
Segala kebutahan untuk tugas Elektronika Digital
Microfluidic Molecular Biosensor Control System (STM32F401RCT6 · FSM · Quantum Parity)

Perancangan dan implementasi sistem kendali biosensor molekuler mikrofluida point-of-care untuk deteksi infeksi berbasis:
1. Logika Kombinasional Formal (ekuivalensi Karnaugh Map = Quine-McCluskey, 8 baris tabel kebenaran)
2. Finite State Machine (FSM) Moore 4-State (register 2-bit: RS, D, JK, dan T Flip-Flop, anti-glitch & fail-safe pada tick 100 ms)
3. Verifikasi Logika Reversibel / Kuantum (Pauli-X, CNOT, Toffoli, Hadamard, Bell State $\vert{}\Phi^+\rangle$, dan paritas 4-qubit)
4. Implementasi & Integrasi pada STM32F401RCT6 (ARM Cortex-M4F, maks. 84 MHz), simulasi Verilog HDL, serta antarmuka lintas platform .NET MAUI (tahap integrasi SPS & ELDIG).

Informasi Proyek & Penulis

- Nama: Arief Rahman (NRP `2042251034`)
- Program Studi: D-4 Teknologi Rekayasa Instrumentasi, Fakultas Vokasi, Institut Teknologi Sepuluh Nopember (ITS), Surabaya
- Dosen Pengampu: Ir. Dwi Oktavianto Wahyu Nugroho, S.T., M.T.
- Mata Kuliah: Elektronika Digital (VI1312) — Kelas A & Sistem Pengolahan Sinyal (2026)
- Skematik Interaktif (Cirkit Designer): https://app.cirkitdesigner.com/project/7092e032-3a05-40d5-91ff-28e2706c4c06
- Tautan Berkas HKI / Lampiran: https://drive.google.com/drive/folders/1yXJ6sVyfmLPZplqxlENEYQIJ_hF-LrLp?usp=sharing

Struktur Repositori

text
SPS-Microfluidic-Biosensor-STM32-MAUI/
├── 01_Literature_Gap/       # Matriks 80 referensi (2022–2026) & perbandingan 3 prior art utama
├── 02_Hardware_CAD/         # Desain housing PLA hitam matte (220×150×214 mm) & carrier PCB (108×56 mm)
├── 03_Signal_Vision_DSP/    # Pemrosesan sinyal & visi komputer (integrasi modul SPS)
├── 04_Firmware_STM32F401/   # Firmware C/HAL STM32F401RCT6 (eksekusi interlock, FSM 100 ms, ADC/PWM/1-Wire)
├── 05_App_MAUI/             # Kode sumber antarmuka monitoring .NET MAUI (C#)
├── 06_ELDIG_FSM_Quantum/    # Tabel K-Map/QMC, Verilog HDL + testbench, skrip verifikasi kuantum/reversibel
├── LICENSE
└── README.md
