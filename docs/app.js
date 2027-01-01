(() => {
  'use strict';

  const CAPTURES = [
    {
      src: 'screenshots/v31_04_analog_goggle_megafactory.png',
      altEn: '4:3 Analog FPV Goggle HUD inside the 84m Mega-Factory with golden skylight god-rays, yellow gantry crane, twin boilers, and Betaflight MAX7456 OSD',
      altTr: '84m Mega-Fabrika içinde çatı güneş huzmeleri, sarı vinç, ikiz kazanlar ve Betaflight MAX7456 OSD ile 4:3 Analog FPV Gözlük görünümü',
      descKey: 'cap_0_desc'
    },
    {
      src: 'screenshots/v31_06_outdoor_world_polish.png',
      altEn: 'Enriched outdoor Bando yard featuring abandoned cargo truck, sagging utility cables, industrial weed clusters, treeline, and wet SSR puddles',
      altTr: 'Terk edilmiş kamyon, sarkan elektrik kabloları, ot kümeleri, ağaç hattı ve ıslak asfalt yansımalarıyla zenginleştirilmiş Bando bahçesi',
      descKey: 'cap_1_desc'
    },
    {
      src: 'screenshots/v31_05_analog_goggle_wall_static.png',
      altEn: '4:3 Analog FPV Goggle HUD behind concrete wall showing 34 percent RSSI, LQ drop, LOW RSSI alert, RF static, and sync tear inside the bezel',
      altTr: 'Beton duvar arkasında 4:3 gözlük çerçevesi içinde %34 RSSI, LQ düşüşü, LOW RSSI uyarısı ve RF karlanması',
      descKey: 'cap_2_desc'
    },
    {
      src: 'screenshots/v31_01_main_menu.png',
      altEn: 'Restored minimal 5-button HOLY FPV main menu over the live 3D orbiting launchpad drone',
      altTr: 'Canlı 3B drone pistinin üzerinde sadeleştirilmiş 5 butonlu yeni HOLY FPV ana menüsü',
      descKey: 'cap_3_desc'
    },
    {
      src: 'screenshots/v31_03_settings_tabbed.png',
      altEn: 'Calm 5-tab left-rail Settings modal showing Goggle and Video options with zero visual clutter',
      altTr: 'Gözlük ve Video ayarlarını ferah biçimde sunan sol sekmeli 5 kategorili yeni Ayarlar paneli',
      descKey: 'cap_4_desc'
    },
    {
      src: 'screenshots/v31_07_track_builder_drawer.png',
      altEn: 'Stadium Track Builder with single collapsible BUILD PAINT GROUND drawer leaving 80 percent open 3D viewport',
      altTr: 'Ekranın yüzde 80inden fazlasını açık bırakan tek katlanabilir çekmeceli Stadyum Pist Editörü',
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
      hero_lede: 'Godot 4.8 Forward+ FPV simulator with 4:3 analog goggles and restored UI.',
      cta_download: 'Download v3.1.0',
      cta_source: 'Source on GitHub',
      cta_releases: 'All releases',
      captures_title: 'Captured live in Forward+ Vulkan',
      captures_lead: 'Six unedited 720p frames from v3.1.0 Windows x64.',
      cap_0_label: '4:3 Analog Goggle HUD',
      cap_0_desc: '4:3 analog goggle bezel, Betaflight MAX7456 OSD, and skylight sunbeams inside the 84m Mega-Factory.',
      cap_1_label: 'Enriched Bando Yard',
      cap_1_desc: 'Abandoned cargo truck, sagging utility cables, perimeter sheds, weed clusters, and wet SSR puddles.',
      cap_2_label: '4:3 Wall Occlusion',
      cap_2_desc: '3D concrete occlusion dropping RSSI to 34% and LQ to 2:65 with RF snow contained inside the 4:3 bezel.',
      cap_3_label: 'Restored Main Menu',
      cap_3_desc: 'Calm 5-button motorsport menu over the live 3D launchpad leading to a dedicated Flight Setup screen.',
      cap_4_label: '5-Tab Settings UI',
      cap_4_desc: 'Focused left-rail tabs for Display, Goggle and Video, World and Wind, Audio, and Controls with zero clutter.',
      cap_5_label: 'Single-Drawer Builder',
      cap_5_desc: 'Collapsible BUILD, PAINT, and GROUND drawer freeing over 80% of the 3D Stadium viewport.',
      flight_title: '480 Hz physics and aerodynamics',
      flight_lead: '240 Hz RigidBody3D with 2x C# substeps, ground effect, sheltered wind, Actual/Betaflight rates, and Turtle Mode.',
      spec_mass: 'Weight',
      spec_twr: 'Thrust ratio',
      spec_tilt: 'Camera tilt',
      spec_fov: 'Lens FOV',
      ctrl_title: 'USB HID radios and gamepads',
      ctrl_copy: 'RadioMaster, EdgeTX, OpenTX, and TBS Modes 1-4 with CH5-CH8 switches, DualShock 4, DualSense 5, and mouse.',
      asset_title: 'Blender 5.3 Mega-Factory',
      asset_copy: '27 merged glb models (7-draw-call Mega-Factory, abandoned truck, sheds, and valley) plus 21 BC7/S3TC PBR textures.',
      vtx_caption: 'Weathered cargo truck, sagging utility cables, weed clusters, wet SSR asphalt, and physical cloud sky.',
      systems_title: 'Analog goggles, world, and UI',
      systems_p1: 'Switch between 4:3 analog goggles with MAX7456 OSD and 16:9 digital HD with live 3D wall static.',
      systems_p2: 'Navigate a calm 5-button menu, 5-tab settings, and single-drawer Stadium Track Builder.',
      stat_draws: 'High draw calls',
      stat_objects: 'Track objects',
      stat_models: 'Blender glb assets',
      bench_title: 'Measured on Radeon Vega 8 iGPU',
      bench_lead: 'Ryzen 7 7730U at 1280x720, VSync off, 318 draw calls with skylight god-rays and full yard props.',
      th_preset: 'Preset',
      th_avg: 'Average',
      th_details: 'Notes',
      preset_med: 'Medium',
      notes_med: '64.9 FPS 1% low, 6.05 ms GPU, 318 draws',
      preset_high: 'High native',
      notes_high: '45.8 FPS 1% low, 8.37 ms GPU, SSR, god-rays',
      preset_fsr: 'High FSR 80%',
      notes_fsr: '45.7 FPS 1% low, 8.24 ms GPU, AMD FSR 1.0',
      preset_ultra: 'Ultra SDFGI',
      notes_ultra: '18.9 FPS 1% low, 23.09 ms GPU, SDFGI, 2x MSAA',
      qa_xunit: 'xUnit core tests',
      qa_godot: 'Headless Godot checks',
      qa_gates: 'Verified Bando gates',
      dl_title: 'Download HOLY FPV v3.1.0',
      dl_lead: 'Portable Windows x64 zip, Godot 4.8 .NET Forward+ Vulkan (MIT).',
      rel_v3_title: 'v3.1.0 Windows x64',
      rel_v3_copy: 'Extract and fly. Size:',
      rel_v1_title: 'Archive and source',
      rel_v1_copy: 'v3.0.0, v2.0.0, v1.0.0-mvp, C# source, and Blender 5.3 files.',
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
      hero_lede: '4:3 analog gözlük, 84m Mega-Fabrika ve yenilenmiş sade arayüzle Godot 4.8 Forward+ FPV simülatörü.',
      cta_download: 'v3.1.0 İndir',
      cta_source: 'GitHub Kaynak Kodu',
      cta_releases: 'Tüm Sürümler',
      captures_title: 'Forward+ Vulkan canlı görüntüler',
      captures_lead: 'v3.1.0 Windows x64 sürümünden düzenlenmemiş altı adet 720p oyun içi kare.',
      cap_0_label: '4:3 Analog Gözlük HUD',
      cap_0_desc: '84m Mega-Fabrika içinde 4:3 analog gözlük çerçevesi, Betaflight MAX7456 OSD ve çatı güneş huzmeleri.',
      cap_1_label: 'Zenginleştirilmiş Bando',
      cap_1_desc: 'Terk edilmiş kamyon, sarkan elektrik kabloları, çevre kulübeleri, ot kümeleri ve ıslak SSR asfalt.',
      cap_2_label: '4:3 Duvar Paraziti',
      cap_2_desc: 'Beton duvar arkasında 4:3 çerçeve içinde %34 RSSI, 2:65 LQ düşüşü ve gerçekçi RF karlanması.',
      cap_3_label: 'Yenilenmiş Ana Menü',
      cap_3_desc: 'Canlı 3B pist üzerinde sade 5 butonlu ana menü ve ayrı ferah Uçuş Kurulum ekranı.',
      cap_4_label: '5 Sekmeli Ayarlar',
      cap_4_desc: 'Ekran, Gözlük ve Video, Dünya ve Rüzgar, Ses ve Kontroller için sol sekmeli ferah panel.',
      cap_5_label: 'Tek Çekmeceli Editör',
      cap_5_desc: '3B Stadyum alanının %80inden fazlasını açık bırakan katlanabilir BUILD, PAINT ve GROUND çekmecesi.',
      flight_title: '480 Hz fizik, yer etkisi ve rüzgar',
      flight_lead: '2x C# alt adımlı 240 Hz RigidBody3D, Cheeseman-Bennett yer etkisi, kapalı alan korumalı 3B rüzgar, Actual ve Betaflight oranları ve Turtle Mode.',
      spec_mass: 'Ağırlık',
      spec_twr: 'İtki oranı',
      spec_tilt: 'Kamera açısı',
      spec_fov: 'Lens FOV',
      ctrl_title: 'USB HID kumandalar ve gamepadler',
      ctrl_copy: 'RadioMaster, EdgeTX, OpenTX ve TBS ile Mod 1-4, CH5-CH8 anahtarları, DualShock 4, DualSense 5 ve klavye/fare desteği.',
      asset_title: 'Blender 5.3 Mega-Fabrika ve çevre',
      asset_copy: '84m Mega-Fabrika (7 çizim çağrısı), terk edilmiş kamyon, kulübeler ve vadi ufku dahil 27 glb model ve 21 PBR doku.',
      vtx_caption: 'Terk edilmiş kamyon, sarkan elektrik telleri, ot kümeleri, ıslak SSR asfalt ve fiziksel bulutlu gökyüzü.',
      systems_title: 'Analog gözlük, çevre ve sade UI',
      systems_p1: 'Betaflight MAX7456 OSD sunan 4:3 analog gözlük ile 16:9 dijital HD görünüm arasında tek tıkla geçin.',
      systems_p2: 'Sade 5 butonlu menü, 5 sekmeli ayarlar ve tek çekmeceli Stadyum Pist Editörüyle zahmetsizce yönetin.',
      stat_draws: 'High çizim çağrısı',
      stat_objects: 'Pist objesi',
      stat_models: 'Blender glb varlığı',
      bench_title: 'Radeon Vega 8 iGPU ölçümleri',
      bench_lead: 'Ryzen 7 7730U, 1280x720, VSync kapalı, çatı güneş huzmeleri ve tam çevre detaylarıyla 318 çizim çağrısı.',
      th_preset: 'Profil',
      th_avg: 'Ortalama',
      th_details: 'Ölçülen detaylar',
      preset_med: 'Medium',
      notes_med: '64.9 FPS %1 düşük, 6.05 ms GPU, 318 çizim çağrısı',
      preset_high: 'High yerel',
      notes_high: '45.8 FPS %1 düşük, 8.37 ms GPU, SSR ve güneş huzmeleri',
      preset_fsr: 'High FSR 80%',
      notes_fsr: '45.7 FPS %1 düşük, 8.24 ms GPU, AMD FSR 1.0',
      preset_ultra: 'Ultra SDFGI',
      notes_ultra: '18.9 FPS %1 düşük, 23.09 ms GPU, SDFGI ve 2x MSAA',
      qa_xunit: 'xUnit çekirdek testi',
      qa_godot: 'Başlıksız Godot kontrolü',
      qa_gates: 'Doğrulanmış Bando kapısı',
      dl_title: 'HOLY FPV v3.1.0 İndir',
      dl_lead: 'MIT Lisansı ile Godot 4.8 .NET Forward+ Vulkan üzerinde taşınabilir Windows x64 arşivi.',
      rel_v3_title: 'v3.1.0 Windows x64',
      rel_v3_copy: 'Kurulum gerekmeden çıkarıp uçun. Boyut:',
      rel_v1_title: 'Arşiv ve kaynak kod',
      rel_v1_copy: 'GitHub üzerinde v3.0.0, v2.0.0 ve v1.0.0-mvp arşivleri, C# fizik kodları ve Blender 5.3 dosyaları.',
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
