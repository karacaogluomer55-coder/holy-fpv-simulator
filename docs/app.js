(() => {
  'use strict';

  const CAPTURES = [
    {
      src: 'screenshots/v3_01_megafactory_interior.png',
      altEn: 'Expanded 84 by 52 by 22 meter Mega-Factory interior showing yellow gantry crane, twin boilers, pipe arches, and sunlit sawtooth roof trusses',
      altTr: 'Sarı köprülü vinç, ikiz kazanlar, boru kemerleri ve çökük çatı pencereleriyle 84x52x22m Mega-Fabrika içi',
      descKey: 'cap_0_desc'
    },
    {
      src: 'screenshots/v3_02_bando_cloud_sky_sun.png',
      altEn: 'Golden Hour physical cloud sky and raycast-occluded sun lens glare over the 38m silo, Mega-Factory, wet asphalt reflections, and valley horizon',
      altTr: '38m silo, Mega-Fabrika, ıslak asfalt yansımaları ve vadi ufku üzerinde fiziksel bulutlu gökyüzü ve güneş parlaması',
      descKey: 'cap_1_desc'
    },
    {
      src: 'screenshots/v3_03_bando_wall_occlusion.png',
      altEn: 'Analog VTX 3D wall occlusion dropping RSSI to 35 percent with LOW RSSI alert, RF static, chroma bleed, and sync tear',
      altTr: 'Beton silo arkasında yüzde 35 RSSI seviyesine düşen LOW RSSI uyarısı, RF paraziti ve senkron yırtılması',
      descKey: 'cap_2_desc'
    },
    {
      src: 'screenshots/v3_04_bando_night_neon.png',
      altEn: 'Night Neon Mega-Factory with wet asphalt reflections, glowing racing gates, starry sky, and luminous moon',
      altTr: 'Islak asfalt yansımaları, neon yarış kapıları, yıldızlı gökyüzü ve ay ile Gece Neon Mega-Fabrika',
      descKey: 'cap_3_desc'
    },
    {
      src: 'screenshots/v3_05_stadium_track_builder.png',
      altEn: 'Empty Stadium Track and Texture Builder placing gates and PBR materials under the physical cloud sky',
      altTr: 'Fiziksel bulutlu gökyüzü altında kapı yerleştirme ve PBR materyal boyama ile Stadyum Pist Editörü',
      descKey: 'cap_4_desc'
    },
    {
      src: 'screenshots/v3_06_settings_v3.png',
      altEn: 'Compact two-column v3 Settings panel with Forward+ tiers, AMD FSR 1.0 render scale, wind presets, time of day, and VTX controls',
      altTr: 'Forward+ profilleri, AMD FSR 1.0 ölçekleme, rüzgar, gün saati ve VTX kontrolleri içeren iki sütunlu v3 Ayarlar paneli',
      descKey: 'cap_5_desc'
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
      hero_lede: 'Godot 4.8 Forward+ FPV simulator with Mega-Factory, cloud sky, and ground effect.',
      cta_download: 'Download v3.0.0',
      cta_source: 'Source on GitHub',
      cta_releases: 'All releases',
      captures_title: 'Captured live in Forward+ Vulkan',
      captures_lead: 'Six unedited 720p frames from v3.0.0 Windows x64.',
      cap_0_label: 'Mega-Factory Interior',
      cap_0_desc: '84m Mega-Factory interior with gantry crane, twin boilers, pipe arches, and skylight sunbeams.',
      cap_1_label: 'Cloud Sky & Sun Glare',
      cap_1_desc: 'Physical Rayleigh/Mie sunset clouds, raycast-occluded optical sun glare, 38m silo, 360-degree valley mountains, and wet SSR asphalt.',
      cap_2_label: 'VTX Wall Occlusion',
      cap_2_desc: '3D concrete occlusion dropping RSSI to 35% with LOW RSSI alert, RF snow, NTSC chroma bleed, and rolling sync-tear.',
      cap_3_label: 'Night Neon & Moon',
      cap_3_desc: 'Night Neon Mega-Factory with starry sky, luminous moon, floodlit bays, and glowing gates reflecting in wet puddles.',
      cap_4_label: 'Stadium Track Builder',
      cap_4_desc: 'Live stadium editor with 12 modular objects, 9 PBR materials, and 5 arena grounds under the new physical cloud sky.',
      cap_5_label: 'v3 Settings & FSR',
      cap_5_desc: 'Compact two-column settings panel with 4 Forward+ tiers, AMD FSR 1.0 scaling, wind presets, time of day, and VTX modes.',
      flight_title: '480 Hz physics and aerodynamics',
      flight_lead: '240 Hz RigidBody3D with 2x C# substeps, ground effect, sheltered wind, Actual/Betaflight rates, and Turtle Mode.',
      spec_mass: 'Weight',
      spec_twr: 'Thrust ratio',
      spec_tilt: 'Camera tilt',
      spec_fov: 'Lens FOV',
      ctrl_title: 'USB HID radios and gamepads',
      ctrl_copy: 'RadioMaster, EdgeTX, OpenTX, and TBS Modes 1-4 with CH5-CH8 switches, DualShock 4, DualSense 5, and mouse.',
      asset_title: 'Blender 5.3 Mega-Factory',
      asset_copy: '24 merged glb models (7-draw-call Mega-Factory and 360-degree valley) plus 21 BC7/S3TC 1024px PBR textures.',
      vtx_caption: 'Physical cloud sky, occluded optical sun glare, wet SSR asphalt, and 360-degree mountains.',
      systems_title: 'Cloud sky, VTX static, and builder',
      systems_p1: '30 Hz raycasts occlude sun glare behind walls while 3D VTX probes drive live RSSI static and sync-tear.',
      systems_p2: 'Build courses in the 180m x 120m Stadium with 12 objects, 9 PBR materials, and 5 grounds.',
      stat_draws: 'High draw calls',
      stat_objects: 'Track objects',
      stat_models: 'Blender glb assets',
      bench_title: 'Measured on Radeon Vega 8 iGPU',
      bench_lead: 'Ryzen 7 7730U at 1280x720, VSync off, 290 draw calls (-35% vs v2.0.0).',
      th_preset: 'Preset',
      th_avg: 'Average',
      th_details: 'Notes',
      preset_med: 'Medium',
      notes_med: '71.9 FPS 1% low, 5.60 ms GPU, 291 draws',
      preset_high: 'High native',
      notes_high: '53.1 FPS 1% low, 7.82 ms GPU, SSR, fog',
      preset_fsr: 'High FSR 80%',
      notes_fsr: '58.6 FPS 1% low, 6.79 ms GPU, AMD FSR 1.0',
      preset_ultra: 'Ultra SDFGI',
      notes_ultra: '20.4 FPS 1% low, 22.23 ms GPU, SDFGI, 2x MSAA',
      qa_xunit: 'xUnit core tests',
      qa_godot: 'Headless Godot checks',
      qa_gates: 'Verified Bando gates',
      dl_title: 'Download HOLY FPV v3.0.0',
      dl_lead: 'Portable Windows x64 zip, Godot 4.8 .NET Forward+ Vulkan (MIT).',
      rel_v3_title: 'v3.0.0 Windows x64',
      rel_v3_copy: 'Extract and fly. Size:',
      rel_v1_title: 'Archive and source',
      rel_v1_copy: 'v2.0.0, v1.0.0-mvp, C# source, and Blender 5.3 files.',
      credit_omer: 'Creator, Game Director, and Project Lead',
      credit_agy: 'Physics, Wind, VTX, Blender 3D, Shaders, Builder, UI, and QA',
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
      hero_lede: '84m Mega-Fabrika, fiziksel bulutlu gökyüzü ve yer etkisine sahip Godot 4.8 Forward+ FPV simülatörü.',
      cta_download: 'v3.0.0 İndir',
      cta_source: 'GitHub Kaynak Kodu',
      cta_releases: 'Tüm Sürümler',
      captures_title: 'Forward+ Vulkan canlı görüntüler',
      captures_lead: 'v3.0.0 Windows x64 sürümünden düzenlenmemiş altı adet 720p oyun içi kare.',
      cap_0_label: 'Mega-Fabrika İçi',
      cap_0_desc: 'Sarı köprülü vinç, ikiz kazanlar, kavisli boru kemerleri ve çökük çatı ışıklarıyla 84m x 52m x 22m Mega-Fabrika.',
      cap_1_label: 'Bulutlu Gökyüzü ve Güneş',
      cap_1_desc: 'Fiziksel gün batımı bulutları, engel duyarlı güneş parlaması, 38m silo, 360 derece vadi dağları ve ıslak asfalt yansımaları.',
      cap_2_label: 'VTX Sinyal Kesimi',
      cap_2_desc: 'Beton engel arkasında %35 RSSI seviyesine düşen LOW RSSI uyarısı, RF karlanması ve senkron yırtılması.',
      cap_3_label: 'Gece Neon ve Ay',
      cap_3_desc: 'Yıldızlı gökyüzü, ay ışığı, aydınlatılmış Mega-Fabrika ve ıslak zeminde yansıyan neon yarış kapıları.',
      cap_4_label: 'Stadyum Pist Editörü',
      cap_4_desc: 'Yeni bulutlu gökyüzü altında 12 modüler obje, 9 PBR materyal ve 5 zemin sunan canlı stadyum editörü.',
      cap_5_label: 'v3 Ayarlar ve FSR',
      cap_5_desc: '4 Forward+ profili, AMD FSR 1.0 ölçekleme, rüzgar, gün saati ve VTX modlarını tek ekranda sunan iki sütunlu panel.',
      flight_title: '480 Hz fizik, yer etkisi ve rüzgar',
      flight_lead: '2x C# alt adımlı 240 Hz RigidBody3D, Cheeseman-Bennett yer etkisi, kapalı alan korumalı 3B rüzgar, Actual ve Betaflight oranları ve Turtle Mode.',
      spec_mass: 'Ağırlık',
      spec_twr: 'İtki oranı',
      spec_tilt: 'Kamera açısı',
      spec_fov: 'Lens FOV',
      ctrl_title: 'USB HID kumandalar ve gamepadler',
      ctrl_copy: 'RadioMaster, EdgeTX, OpenTX ve TBS ile Mod 1-4, CH5-CH8 anahtarları, DualShock 4, DualSense 5 ve klavye/fare desteği.',
      asset_title: 'Blender 5.3 Mega-Fabrika ve vadi',
      asset_copy: '84m Mega-Fabrika (7 çizim çağrısı) ve 360 derece dağ ufuk halkası dahil 24 glb model ve 21 adet BC7/S3TC 1024px PBR doku.',
      vtx_caption: 'Fiziksel Rayleigh/Mie bulutlu gökyüzü, engel duyarlı güneş parlaması, ıslak SSR asfalt ve 360 derece vadi dağları.',
      systems_title: 'Fiziksel gökyüzü, VTX paraziti ve editör',
      systems_p1: '30 Hz ışın taraması çatı ve duvar arkasında güneş parlamasını doğal keserken 3B VTX taraması canlı RSSI paraziti üretir.',
      systems_p2: 'Yeni bulutlu gökyüzü altında 180m x 120m Boş Stadyum içinde 12 obje, 9 PBR materyal ve 5 zeminle pistinizi kurun.',
      stat_draws: 'High çizim çağrısı',
      stat_objects: 'Pist objesi',
      stat_models: 'Blender glb varlığı',
      bench_title: 'Radeon Vega 8 iGPU ölçümleri',
      bench_lead: 'Ryzen 7 7730U, 1280x720, VSync kapalı, 290 çizim çağrısı (v2.0.0 sürümüne göre %35 daha az).',
      th_preset: 'Profil',
      th_avg: 'Ortalama',
      th_details: 'Ölçülen detaylar',
      preset_med: 'Medium',
      notes_med: '71.9 FPS %1 düşük, 5.60 ms GPU, 291 çizim çağrısı',
      preset_high: 'High yerel',
      notes_high: '53.1 FPS %1 düşük, 7.82 ms GPU, 290 çizim çağrısı, SSR ve hacimsel sis',
      preset_fsr: 'High FSR 80%',
      notes_fsr: '58.6 FPS %1 düşük, 6.79 ms GPU, 290 çizim çağrısı, AMD FSR 1.0',
      preset_ultra: 'Ultra SDFGI',
      notes_ultra: '20.4 FPS %1 düşük, 22.23 ms GPU, SDFGI ve 2x MSAA',
      qa_xunit: 'xUnit çekirdek testi',
      qa_godot: 'Başlıksız Godot kontrolü',
      qa_gates: 'Doğrulanmış Bando kapısı',
      dl_title: 'HOLY FPV v3.0.0 İndir',
      dl_lead: 'MIT Lisansı ile Godot 4.8 .NET Forward+ Vulkan üzerinde taşınabilir Windows x64 arşivi.',
      rel_v3_title: 'v3.0.0 Windows x64',
      rel_v3_copy: 'Kurulum gerekmeden çıkarıp uçun. Boyut:',
      rel_v1_title: 'Arşiv ve kaynak kod',
      rel_v1_copy: 'GitHub üzerinde v2.0.0 ve v1.0.0-mvp arşivleri, C# fizik kodları ve Blender 5.3 dosyaları.',
      credit_omer: 'Yaratıcı, Oyun Yönetmeni ve Proje Lideri',
      credit_agy: 'Fizik, Yer Etkisi, Rüzgar, VTX, Blender 3B, Forward+ Gökyüzü ve Shader, Pist Editörü, Arayüz ve QA İncelemesi',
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
