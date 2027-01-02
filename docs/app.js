(() => {
  'use strict';

  const CAPTURES = [
    {
      src: 'screenshots/v40_01_drone_closeup_hardware.png',
      altEn: 'Close-up of the modular 5-inch Freestyle 6S carbon frame with visible FC/ESC stack, copper motor coils, twisted tri-blade props, LiPo pack, and lollipop VTX',
      altTr: 'Görünür FC/ESC yığını, bakır motor sargıları, bükümlü 3 kanatlı pervaneler, LiPo pil ve lollipop VTX anteniyle modüler 5 inç Freestyle 6S karbon gövde',
      descKey: 'cap_0_desc'
    },
    {
      src: 'screenshots/v40_02_drone_workbench_ui.png',
      altEn: 'Interactive Drone Workbench and Betaflight Tuning panel showing 6 hardware categories, 4 stock quads, and live AUW, TWR, Hover throttle, flight time, and KV/Prop readouts',
      altTr: '6 donanım kategorisi, 4 hazır drone ve canlı AUW, TWR, askı gazı, uçuş süresi ile KV/pervane telemetrisini gösteren Drone Workbench ekranı',
      descKey: 'cap_1_desc'
    },
    {
      src: 'screenshots/v40_03_longrange_7in_closeup.png',
      altEn: 'Close-up of the 7-inch Deadcat Long-Range 6S airframe featuring 2806.5 1300KV orange CNC motors, 6S 2600mAh Li-Ion pack, dual VTX antennas, and 4K action camera',
      altTr: '2806.5 1300KV turuncu CNC motorlar, 6S 2600mAh Li-Ion pil, çift VTX anteni ve 4K aksiyon kamerasıyla 7 inç Deadcat Long-Range 6S gövdesi',
      descKey: 'cap_2_desc'
    },
    {
      src: 'screenshots/v40_04_bando_overpass_ground.png',
      altEn: 'Broad Bando industrial complex with concrete overpass pier, loading dock ramp, Mega-Factory hall, and 4-zone anti-tiled wet asphalt and gravel ground',
      altTr: 'Beton üst geçit ayağı, yükleme rampası, Mega-Fabrika ve 4 bölgeli ıslak asfalt/çakıl zeminle geniş endüstriyel kompleks',
      descKey: 'cap_3_desc'
    },
    {
      src: 'screenshots/v40_05_bando_water_tower_rally.png',
      altEn: 'Industrial steel water tower, twin-culvert dirt rally berm, perimeter shed, and anti-tiled 4-zone ground with ACRO AIR OSD',
      altTr: 'Çelik su kulesi, ikiz tünelli toprak ralli seti, çevre kulübesi ve ACRO AIR OSD ile 4 bölgeli tekrar etmeyen zemin',
      descKey: 'cap_4_desc'
    },
    {
      src: 'screenshots/v40_06_analog_goggle_megafactory.png',
      altEn: '4:3 Analog FPV Goggle HUD inside the 84m Mega-Factory showing gantry crane, twin boilers, pipe arches, skylight god-rays, and ACRO AIR telemetry',
      altTr: '84m Mega-Fabrika içinde sarı vinç, ikiz kazanlar, boru kemerleri, tavan ışınları ve ACRO AIR telemetrisiyle 4:3 Analog FPV Gözlük',
      descKey: 'cap_5_desc'
    }
  ];

  const COPY = {
    en: {
      skip: 'Skip to content',
      nav_captures: 'Captures',
      nav_flight: 'Workbench',
      nav_benchmarks: 'Benchmarks',
      nav_download: 'Download',
      nav_github: 'GitHub',
      hero_title: 'Build modular quads. Fly 480 Hz Acro.',
      hero_lede: '23 Blender parts, real FPV audio, and 100.3 FPS on Vega 8.',
      cta_download: 'Download v4.0.0',
      cta_source: 'Source on GitHub',
      cta_releases: 'All releases',
      captures_title: 'Captured live in Forward+ Vulkan',
      captures_lead: 'Six unedited 720p frames from v4.0.0 Windows x64.',
      cap_0_label: '5" Modular Hardware',
      cap_0_desc: '12-mount 5-inch Freestyle 6S: carbon frame, FC+ESC stack, copper coils, twisted props, LiPo, and lollipop VTX.',
      cap_1_label: 'Drone Workbench UI',
      cap_1_desc: 'Swap frames, FC+ESC stacks, motors, props, packs, and VTX modules live with derived AUW, TWR, hover %, flight time, and warnings.',
      cap_2_label: '7" Long-Range 6S',
      cap_2_desc: 'New 4th stock quad: 7-inch Deadcat carbon frame, 2806.5 1300KV CNC motors, 6S 2600 mAh Li-Ion pack, dual antennas, and 4K cam.',
      cap_3_label: 'Overpass & 4-Zone Ground',
      cap_3_desc: '4-tap dual-scale rotated PBR ground with procedural decals, concrete overpass, loading dock ramp, and Mega-Factory.',
      cap_4_label: 'Water Tower & Rally Berm',
      cap_4_desc: 'Steel water tower, twin 2.8m flyable culvert rally berm, and anti-tiled gravel ground with ACRO AIR telemetry.',
      cap_5_label: '4:3 Analog Mega-Factory',
      cap_5_desc: '4:3 analog goggle bezel inside the 84m Mega-Factory showing MAX7456 OSD, gantry crane, twin boilers, and skylight god-rays.',
      flight_title: 'Modular 3D Workbench and 4 stock airframes',
      flight_lead: 'Swap frames, stacks, motors, props, packs, and VTX live with AUW, TWR, and KV telemetry.',
      spec_mass: 'Weight',
      spec_twr: 'Thrust ratio',
      spec_tilt: 'Camera tilt',
      spec_fov: 'Lens FOV',
      ctrl_title: '3.5" Cinewhoop 4S and custom builds',
      ctrl_copy: 'Includes the 320 g Cinewhoop 4S (5.1:1) plus 23 swappable parts across 6 categories.',
      asset_title: 'Real FPV WAV audio and BLHeli_32',
      asset_copy: '7 looped 44.1 kHz stereo stems (CC BY 4.0 & CC0) scaled by RPM and KV.',
      vtx_caption: '7-inch Deadcat Long-Range 6S: 2806.5 1300KV motors, 6S 2600 mAh Li-Ion, dual antennas, 4K cam.',
      systems_title: 'Part-derived physics and real sound',
      systems_p1: 'Each part updates mass, inertia, thrust, KV, sag, and PID D-term in C#.',
      systems_p2: 'Pure Acro, 5 flight modes, 45 m/s wall collision, and 54 Blender 5.3 models.',
      stat_models: 'Blender glb assets',
      stat_parts: 'Modular drone parts',
      stat_audio: 'Real FPV WAV stems',
      bench_title: 'Radeon Vega 8 iGPU benchmarks',
      bench_lead: 'Ryzen 7 7730U, 1280x720 Forward+ Vulkan, VSync OFF, active flight in v4.0.0.',
      th_preset: 'Preset',
      th_avg: 'Average',
      th_details: 'Notes',
      preset_med: 'Medium (Native)',
      notes_med: '96.0 1% low, 6.36 ms GPU, 389 draws',
      preset_high: 'High (Default)',
      notes_high: '89.8 1% low, 61.7 min, 8.56 ms GPU, 0.88 ms phys',
      preset_fsr: 'High (FSR 80%)',
      notes_fsr: '91.2 1% low, 7.26 ms GPU, 389 draws',
      preset_ultra: 'Ultra (SDFGI)',
      notes_ultra: '21.4 1% low, 23.70 ms GPU, 2x MSAA, 601 draws',
      qa_xunit: 'xUnit core tests',
      qa_godot: 'Headless Godot checks',
      qa_colliders: 'Verified GLB colliders',
      dl_title: 'Download HOLY FPV v4.0.0',
      dl_lead: 'Portable Windows x64 zip, Godot 4.8 .NET Forward+ Vulkan (MIT).',
      rel_v4_title: 'v4.0.0 Windows x64',
      rel_v4_copy: 'Extract and fly:',
      rel_v1_title: 'Archive and source',
      rel_v1_copy: 'v3.2.0 to v1.0.0-mvp, C# source, Blender files, and audio licenses.',
      credit_omer: 'Creator, Game Director, and Project Lead',
      credit_agy: 'Physics, Modular Workbench, Real FPV Audio, VTX, Blender 3D, Shaders, Builder, UI, and QA',
      foot_releases: 'Releases',
      foot_repo: 'Repository',
      foot_audio: 'Audio Licenses',
      foot_license: 'MIT License',
      foot_stack: 'Godot 4.8 (MIT) and Blender 5.3. FPV audio: CC BY 4.0 & CC0.'
    },
    tr: {
      skip: 'İçeriğe atla',
      nav_captures: 'Görüntüler',
      nav_flight: 'Atölye',
      nav_benchmarks: 'Performans',
      nav_download: 'İndir',
      nav_github: 'GitHub',
      hero_title: 'Modüler drone topla. 480 Hz Acro uç.',
      hero_lede: '23 Blender 5.3 donanım parçası, gerçek FPV ses motoru ve Vega 8 iGPU üzerinde 100.3 FPS.',
      cta_download: 'v4.0.0 İndir',
      cta_source: 'GitHub Kaynak Kodu',
      cta_releases: 'Tüm Sürümler',
      captures_title: 'Forward+ Vulkan canlı görüntüler',
      captures_lead: 'v4.0.0 Windows x64 sürümünden düzenlenmemiş altı adet 720p oyun içi kare.',
      cap_0_label: '5" Modüler Donanım',
      cap_0_desc: '12 montajlı modüler 5 inç Freestyle 6S: karbon şasi, FC+ESC yığını, bakır sargılı motorlar, bükümlü pervaneler, LiPo ve lollipop VTX.',
      cap_1_label: 'Drone Workbench Arayüzü',
      cap_1_desc: 'Gövde, FC+ESC, motor, pervane, pil ve VTX parçalarını canlı değiştirin; AUW, TWR, askı gazı, uçuş süresi ve uyumluluk uyarılarını görün.',
      cap_2_label: '7" Long-Range 6S',
      cap_2_desc: 'Yeni 4. hazır drone: 7 inç Deadcat karbon gövde, 2806.5 1300KV CNC motorlar, 6S 2600 mAh Li-Ion pil, çift anten ve 4K aksiyon kamera.',
      cap_3_label: 'Üst Geçit ve 4 Bölgeli Zemin',
      cap_3_desc: '4 dokunuşlu çift ölçekli anti-tiled PBR zemin, prosedürel yağ/lastik izleri, beton üst geçit ve yükleme rampası.',
      cap_4_label: 'Su Kulesi ve Ralli Seti',
      cap_4_desc: 'Çelik su kulesi, 2.8m ikiz tünelli ralli seti ve ACRO AIR telemetrisiyle 4 bölgeli tekrar etmeyen çakıl zemin.',
      cap_5_label: '4:3 Analog Mega-Fabrika',
      cap_5_desc: '84m Mega-Fabrika içinde 4:3 analog gözlük çerçevesi, MAX7456 OSD, sarı vinç, ikiz kazanlar ve tavan güneş huzmeleri.',
      flight_title: 'Modüler 3B Atölye ve 4 hazır gövde',
      flight_lead: 'Gövde, FC+ESC yığını, motor, pervane, pil ve VTX modüllerini canlı AUW, TWR, KV, voltaj düşüşü ve uyumluluk telemetrisiyle değiştirin.',
      spec_mass: 'Ağırlık',
      spec_twr: 'İtki oranı',
      spec_tilt: 'Kamera açısı',
      spec_fov: 'Lens FOV',
      ctrl_title: '3.5" Cinewhoop 4S ve özel JSON kurulumları',
      ctrl_copy: '320 g 3.5 inç Cinewhoop 4S (5.1:1 TWR) ile uçun veya 4 gövde, 3 yığın, 5 motor, 4 pervane, 4 pil ve 3 VTX arasından 23 parçayı birleştirin.',
      asset_title: 'Gerçek FPV ses katmanları ve BLHeli_32 tonları',
      asset_copy: '4 motor RPM, motor farkı ve KV/pervane akustik ölçeklemesiyle harmanlanan 7 adet 44.1 kHz stereo WAV kaydı (CC BY 4.0 ve CC0).',
      vtx_caption: '7 inç Deadcat Long-Range 6S: 2806.5 1300KV motorlar, 6S 2600 mAh Li-Ion pil, çift VTX anteni ve 4K aksiyon kamera.',
      systems_title: 'Parçadan türeyen fizik ve gerçek FPV sesi',
      systems_p1: 'Her gövde, yığın, motor, pervane ve pil; gerçek kütle, atalet, itki, KV, voltaj düşüşü ve PID D-terimini doğrudan C# içinde hesaplar.',
      systems_p2: 'Saf Acro varsayılanı, 5 uçuş modu, 45 m/s duvar delme koruması ve 27 PBR dokulu 54 Blender 5.3 modeli.',
      stat_models: 'Blender glb varlığı',
      stat_parts: 'Modüler drone parçası',
      stat_audio: 'Gerçek FPV WAV katmanı',
      bench_title: 'Doğrulanmış Radeon Vega 8 iGPU performansı',
      bench_lead: 'AMD Ryzen 7 7730U (1280x720, Forward+ Vulkan, VSync kapalı) üzerinde v4.0.0 aktif 3B uçuşta canlı ölçüldü.',
      th_preset: 'Profil',
      th_avg: 'Ortalama',
      th_details: 'Ölçülen detaylar',
      preset_med: 'Medium (Yerel 100%)',
      notes_med: '96.0 FPS %1 düşük, 6.36 ms GPU, 389 çizim çağrısı',
      preset_high: 'High (Varsayılan, Yerel)',
      notes_high: '89.8 FPS %1 düşük, 61.7 min, 8.56 ms GPU, 0.88 ms fizik',
      preset_fsr: 'High (AMD FSR 80%)',
      notes_fsr: '91.2 FPS %1 düşük, 7.26 ms GPU, 389 çizim, FSR 1.0',
      preset_ultra: 'Ultra (SDFGI + 2x MSAA)',
      notes_ultra: '21.4 FPS %1 düşük, 23.70 ms GPU, 601 çizim çağrısı',
      qa_xunit: 'xUnit çekirdek testi',
      qa_godot: 'Başlıksız Godot kontrolü',
      qa_colliders: 'Doğrulanmış GLB çarpıştırıcı',
      dl_title: 'HOLY FPV v4.0.0 İndir',
      dl_lead: 'MIT Lisansı ile Godot 4.8 .NET Forward+ Vulkan üzerinde taşınabilir Windows x64 arşivi.',
      rel_v4_title: 'v4.0.0 Windows x64',
      rel_v4_copy: 'Kurulum gerekmeden çıkarıp uçun:',
      rel_v1_title: 'Arşiv ve kaynak kod',
      rel_v1_copy: 'GitHub üzerinde v3.2.0 - v1.0.0-mvp arşivleri, C# kaynak kodu, Blender 5.3 dosyaları ve ses lisansları.',
      credit_omer: 'Yaratıcı, Oyun Yönetmeni ve Proje Lideri',
      credit_agy: 'Fizik, Modüler Atölye, Gerçek FPV Sesi, VTX, Blender 3B, Shader, Pist Editörü, Arayüz ve QA',
      foot_releases: 'Sürümler',
      foot_repo: 'Depo',
      foot_audio: 'Ses Lisansları',
      foot_license: 'MIT Lisansı',
      foot_stack: 'Godot Engine 4.8 (MIT) ve Blender 5.3 ile geliştirildi. Gerçek FPV sesi: CC BY 4.0 & CC0.'
    }
  };

  let currentLang = 'en';
  let currentIndex = 0;

  const tabs = Array.from(document.querySelectorAll('.capture-tab'));
  const captureImg = document.getElementById('capture-img');
  const captureCaption = document.getElementById('capture-caption');
  const capturePanel = document.getElementById('capture-panel');
  const langToggle = document.getElementById('lang-toggle');

  function selectCapture(index, moveFocus) {
    const safeIndex = ((index % CAPTURES.length) + CAPTURES.length) % CAPTURES.length;
    currentIndex = safeIndex;
    const item = CAPTURES[safeIndex];

    tabs.forEach((tab, idx) => {
      const active = idx === safeIndex;
      tab.setAttribute('aria-selected', String(active));
      tab.tabIndex = active ? 0 : -1;
    });

    if (capturePanel) {
      capturePanel.setAttribute('aria-labelledby', `tab-${safeIndex}`);
    }

    if (captureImg) {
      captureImg.src = item.src;
      captureImg.alt = currentLang === 'tr' ? item.altTr : item.altEn;
    }

    if (captureCaption) {
      captureCaption.setAttribute('data-i18n', item.descKey);
      captureCaption.textContent = COPY[currentLang][item.descKey];
    }

    if (moveFocus && tabs[safeIndex]) {
      tabs[safeIndex].focus();
    }
  }

  tabs.forEach((tab, idx) => {
    tab.addEventListener('click', () => selectCapture(idx, false));
    tab.addEventListener('keydown', (event) => {
      if (event.key === 'ArrowDown' || event.key === 'ArrowRight') {
        event.preventDefault();
        selectCapture(idx + 1, true);
      } else if (event.key === 'ArrowUp' || event.key === 'ArrowLeft') {
        event.preventDefault();
        selectCapture(idx - 1, true);
      } else if (event.key === 'Home') {
        event.preventDefault();
        selectCapture(0, true);
      } else if (event.key === 'End') {
        event.preventDefault();
        selectCapture(CAPTURES.length - 1, true);
      }
    });
  });

  function applyLanguage(lang) {
    currentLang = lang;
    document.documentElement.lang = lang;
    const dict = COPY[lang];

    document.querySelectorAll('[data-i18n]').forEach((el) => {
      const key = el.getAttribute('data-i18n');
      if (key && Object.prototype.hasOwnProperty.call(dict, key)) {
        el.textContent = dict[key];
      }
    });

    const activeItem = CAPTURES[currentIndex];
    if (captureImg && activeItem) {
      captureImg.alt = lang === 'tr' ? activeItem.altTr : activeItem.altEn;
    }

    if (langToggle) {
      const isTr = lang === 'tr';
      langToggle.textContent = isTr ? 'EN' : 'TR';
      langToggle.setAttribute('aria-pressed', String(isTr));
      langToggle.setAttribute(
        'aria-label',
        isTr ? 'Switch language to English' : 'Switch language to Turkish'
      );
    }
  }

  if (langToggle) {
    langToggle.addEventListener('click', () => {
      applyLanguage(currentLang === 'en' ? 'tr' : 'en');
    });
  }
})();
