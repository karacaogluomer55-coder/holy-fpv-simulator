(() => {
  'use strict';

  const CAPTURES = [
    {
      src: 'screenshots/v2_02_bando_freestyle_analog.png',
      altEn: 'Golden Hour Bando course showing wet asphalt reflections and Betaflight OSD',
      altTr: 'Islak asfalt yansımaları ve Betaflight OSD ile Altın Saat Bando parkuru',
      descKey: 'cap_0_desc'
    },
    {
      src: 'screenshots/v2_03_bando_wall_occlusion_static.png',
      altEn: 'Analog VTX 3D wall occlusion dropping RSSI to 34 percent with RF static',
      altTr: 'Beton duvar arkasında yüzde 34 RSSI seviyesine düşen analog VTX paraziti',
      descKey: 'cap_1_desc'
    },
    {
      src: 'screenshots/v2_06_stadium_track_builder.png',
      altEn: 'Empty Stadium Track and Texture Builder placing gates and PBR materials',
      altTr: 'Kapı yerleştirme ve PBR materyal boyama ile Stadyum Pist Editörü',
      descKey: 'cap_2_desc'
    },
    {
      src: 'screenshots/v2_04_bando_night_neon.png',
      altEn: 'Night Neon Bando course with wet asphalt reflections and glowing racing gate',
      altTr: 'Islak asfalt yansımaları ve neon yarış kapısı ile Gece Neon Bando',
      descKey: 'cap_3_desc'
    },
    {
      src: 'screenshots/v2_05_stadium_empty.png',
      altEn: 'Empty Stadium 180m by 120m arena with turf pitch, stands, and scoreboard',
      altTr: '180m x 120m çim saha, tribünler ve skor tabelası ile Boş Stadyum Arenası',
      descKey: 'cap_4_desc'
    },
    {
      src: 'screenshots/v2_01_main_menu_bando.png',
      altEn: 'Live 3D Main Menu hovering over the Bando concrete launchpad',
      altTr: 'Bando beton pisti üzerinde canlı 3B Ana Menü görünümü',
      descKey: 'cap_5_desc'
    },
    {
      src: 'screenshots/v2_08_settings_v2.png',
      altEn: 'Forward+ Graphics presets, Time of Day selector, and Analog VTX settings panel',
      altTr: 'Forward+ grafik ayarları, gün saati seçici ve Analog VTX ayar paneli',
      descKey: 'cap_6_desc'
    }
  ];

  const COPY = {
    en: {
      skip: 'Skip to content',
      nav_captures: 'Captures',
      nav_flight: 'Flight',
      nav_benchmarks: 'Benchmarks',
      nav_download: 'Download',
      nav_github: 'GitHub',
      hero_title: 'Fly 480 Hz analog freestyle.',
      hero_lede: 'Godot 4.8 Forward+ FPV simulator with analog static and a track builder.',
      cta_download: 'Download v2.0.0',
      cta_source: 'Source on GitHub',
      cta_releases: 'All releases',
      captures_title: 'Captured live in Forward+ Vulkan',
      captures_lead: 'Seven unedited 720p frames from the Windows x64 release build.',
      cap_0_label: 'Golden Hour Bando',
      cap_0_desc: 'Golden Hour Bando with wet PBR asphalt reflections and live Betaflight OSD.',
      cap_1_label: 'VTX Wall Occlusion',
      cap_1_desc: '3D concrete wall occlusion dropping RSSI to 34% with RF snow and sync-tear.',
      cap_2_label: 'Track Builder',
      cap_2_desc: 'Live stadium editor with 12 modular objects, 9 PBR materials, and 5 grounds.',
      cap_3_label: 'Night Neon Bando',
      cap_3_desc: 'Night Neon Bando course with wet specular asphalt and illuminated gates.',
      cap_4_label: 'Empty Stadium',
      cap_4_desc: '180m by 120m stadium arena with turf pitch, spectator stands, and scoreboard.',
      cap_5_label: '3D Main Menu',
      cap_5_desc: 'Real-time 3D menu orbiting the Bando launchpad with zero static splash screens.',
      cap_6_label: 'Graphics & VTX',
      cap_6_desc: 'Forward+ graphics presets, time of day, and analog VTX tuning controls.',
      flight_title: '480 Hz physics and stock quads',
      flight_lead: '240 Hz RigidBody3D with 2x C# substeps, Actual and Betaflight rates, Airmode, Turtle Mode, and manual arming.',
      spec_mass: 'Weight',
      spec_twr: 'Thrust ratio',
      spec_tilt: 'Camera tilt',
      spec_fov: 'Lens FOV',
      ctrl_title: 'USB HID radios and gamepads',
      ctrl_copy: 'RadioMaster, EdgeTX, OpenTX, and TBS across Modes 1 to 4 with CH5 to CH8 switches, plus DualShock 4, DualSense 5, and keyboard/mouse.',
      asset_title: 'Blender 5.3 assets',
      asset_copy: '23 custom glb models and 21 tileable 1024px PBR textures compressed to VRAM BC7 and S3TC.',
      vtx_caption: '3D wall occlusion dropping live video link to 34% RSSI behind Bando concrete.',
      systems_title: 'Analog VTX static and stadium builder',
      systems_p1: '3D line-of-sight raycasts behind concrete walls drive RF static, chroma bleed, and horizontal sync-tear on the live OSD.',
      systems_p2: 'Build courses in the 180m x 120m Empty Stadium with 12 modular objects, 9 PBR materials, and 5 arena grounds.',
      stat_objects: 'Track objects',
      stat_materials: 'PBR materials',
      stat_grounds: 'Arena grounds',
      bench_title: 'Measured on Radeon Vega 8 iGPU',
      bench_lead: 'Ryzen 7 7730U at 1280x720, VSync off.',
      th_preset: 'Preset',
      th_avg: 'Average',
      th_details: 'Pipeline notes',
      preset_med: 'Medium',
      notes_med: '71.1 FPS 1% low, 10.6 ms frame time',
      preset_high: 'High default',
      notes_high: '70.8 FPS 1% low, 12.7 ms, SSR, SSAO, volumetric fog',
      preset_ultra: 'Ultra',
      notes_ultra: 'SDFGI global illumination and 2x MSAA',
      qa_xunit: 'xUnit core tests',
      qa_godot: 'Headless Godot checks',
      qa_gates: 'Verified Bando gates',
      dl_title: 'Download HOLY FPV v2.0.0',
      dl_lead: 'Portable Windows x64 zip built with Godot 4.8 .NET Forward+ Vulkan (MIT).',
      rel_v2_title: 'v2.0.0 Windows x64',
      rel_v2_copy: 'Extract and fly, no installer needed. Size:',
      rel_v1_title: 'Archive and source',
      rel_v1_copy: 'v1.0.0-mvp archive, C# physics source, and Blender 5.3 files on GitHub.',
      credit_omer: 'Creator, Game Director, and Project Lead',
      credit_agy: 'Physics, Input, VTX, Blender 3D, Forward+ Shaders, Track Builder, UI, and QA Review',
      foot_releases: 'Releases',
      foot_repo: 'Repository',
      foot_license: 'MIT License',
      foot_stack: 'Built with Godot Engine 4.8 (MIT) and Blender 5.3.'
    },
    tr: {
      skip: 'İçeriğe atla',
      nav_captures: 'Görüntüler',
      nav_flight: 'Uçuş',
      nav_benchmarks: 'Performans',
      nav_download: 'İndir',
      nav_github: 'GitHub',
      hero_title: '480 Hz analog freestyle uç.',
      hero_lede: 'Analog parazit ve pist editörüne sahip Godot 4.8 Forward+ FPV simülatörü.',
      cta_download: 'v2.0.0 İndir',
      cta_source: 'GitHub Kaynak Kodu',
      cta_releases: 'Tüm Sürümler',
      captures_title: 'Forward+ Vulkan canlı görüntüler',
      captures_lead: 'Windows x64 sürümünden düzenlenmemiş yedi adet 720p oyun içi kare.',
      cap_0_label: 'Altın Saat Bando',
      cap_0_desc: 'Islak PBR asfalt yansımaları ve canlı Betaflight OSD ile Altın Saat Bando.',
      cap_1_label: 'VTX Sinyal Kesimi',
      cap_1_desc: 'Beton duvar arkasında %34 RSSI seviyesine düşen RF karlanması ve senkron kayması.',
      cap_2_label: 'Pist Editörü',
      cap_2_desc: '12 modüler obje, 9 PBR materyal ve 5 zemin seçeneği sunan canlı stadyum editörü.',
      cap_3_label: 'Gece Neon Bando',
      cap_3_desc: 'Islak asfalt yansımaları ve aydınlatılmış kapılarla Gece Neon Bando parkuru.',
      cap_4_label: 'Boş Stadyum',
      cap_4_desc: '180m x 120m çim saha, tribünler ve skor tabelası ile geniş stadyum arenası.',
      cap_5_label: '3B Ana Menü',
      cap_5_desc: 'Bando kalkış alanı üzerinde gerçek zamanlı dönen 3B ana menü görünümü.',
      cap_6_label: 'Grafik ve VTX',
      cap_6_desc: 'Forward+ grafik profilleri, gün saati ve analog VTX sinyal ayarları.',
      flight_title: '480 Hz fizik ve hazır dronelar',
      flight_lead: '2x C# alt adımlı 240 Hz RigidBody3D, Actual ve Betaflight oranları, Airmode, Turtle Mode ve manuel arm güvenliği.',
      spec_mass: 'Ağırlık',
      spec_twr: 'İtki oranı',
      spec_tilt: 'Kamera açısı',
      spec_fov: 'Lens FOV',
      ctrl_title: 'USB HID kumandalar ve gamepadler',
      ctrl_copy: 'RadioMaster, EdgeTX, OpenTX ve TBS ile Mod 1-4, CH5-CH8 anahtarları, DualShock 4, DualSense 5 ve klavye/fare desteği.',
      asset_title: 'Blender 5.3 varlıkları',
      asset_copy: 'VRAM BC7 ve S3TC sıkıştırmalı 21 adet 1024px PBR doku ve 23 özel glb model.',
      vtx_caption: 'Bando betonu arkasında canlı video bağlantısını %34 RSSI seviyesine düşüren 3B sinyal kesimi.',
      systems_title: 'Analog VTX paraziti ve pist editörü',
      systems_p1: 'Beton duvar arkasındaki 3B görüş hattı taramaları canlı OSD üzerinde RF paraziti, renk kayması ve yatay yırtılma üretir.',
      systems_p2: '180m x 120m Boş Stadyum içinde 12 modüler obje, 9 PBR materyal ve 5 arena zemini ile kendi pistinizi kurun.',
      stat_objects: 'Pist objesi',
      stat_materials: 'PBR materyal',
      stat_grounds: 'Arena zemini',
      bench_title: 'Radeon Vega 8 iGPU ölçümleri',
      bench_lead: 'Ryzen 7 7730U, 1280x720, VSync kapalı.',
      th_preset: 'Profil',
      th_avg: 'Ortalama',
      th_details: 'Ölçülen detaylar',
      preset_med: 'Medium',
      notes_med: '71.1 FPS %1 düşük, 10.6 ms kare süresi',
      preset_high: 'High varsayılan',
      notes_high: '70.8 FPS %1 düşük, 12.7 ms, SSR, SSAO, hacimsel sis',
      preset_ultra: 'Ultra',
      notes_ultra: 'SDFGI global aydınlatma ve 2x MSAA',
      qa_xunit: 'xUnit çekirdek testi',
      qa_godot: 'Başlıksız Godot kontrolü',
      qa_gates: 'Doğrulanmış Bando kapısı',
      dl_title: 'HOLY FPV v2.0.0 İndir',
      dl_lead: 'MIT Lisansı ile Godot 4.8 .NET Forward+ Vulkan üzerinde taşınabilir Windows x64 arşivi.',
      rel_v2_title: 'v2.0.0 Windows x64',
      rel_v2_copy: 'Kurulum gerekmeden çıkarıp uçun. Boyut:',
      rel_v1_title: 'Arşiv ve kaynak kod',
      rel_v1_copy: 'GitHub üzerinde v1.0.0-mvp arşivi, C# fizik kodları ve Blender 5.3 dosyaları.',
      credit_omer: 'Yaratıcı, Oyun Yönetmeni ve Proje Lideri',
      credit_agy: 'Fizik, Giriş, VTX, Blender 3B, Forward+ Shader, Pist Editörü, Arayüz ve QA İncelemesi',
      foot_releases: 'Sürümler',
      foot_repo: 'Depo',
      foot_license: 'MIT Lisansı',
      foot_stack: 'Godot Engine 4.8 (MIT) ve Blender 5.3 ile geliştirildi.'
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
