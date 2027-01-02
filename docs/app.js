(() => {
  'use strict';

  const CAPTURES = [
    {
      src: 'screenshots/v32_04_bando_water_tower_rally.png',
      altEn: 'Industrial steel water tower, twin-culvert dirt rally berm, perimeter shed, and anti-tiled 4-zone ground with ACRO AIR OSD',
      altTr: 'Çelik su kulesi, ikiz tünelli toprak ralli seti, çevre kulübesi ve ACRO AIR OSD ile 4 bölgeli tekrar etmeyen zemin',
      descKey: 'cap_0_desc'
    },
    {
      src: 'screenshots/v32_03_bando_overpass_ground.png',
      altEn: 'Broad Bando industrial complex with concrete overpass pier, loading dock ramp, Mega-Factory hall, and 4-zone anti-tiled wet asphalt and gravel ground',
      altTr: 'Beton üst geçit ayağı, yükleme rampası, Mega-Fabrika ve 4 bölgeli ıslak asfalt/çakıl zeminle geniş endüstriyel kompleks',
      descKey: 'cap_1_desc'
    },
    {
      src: 'screenshots/v32_05_analog_goggle_acro_air.png',
      altEn: '4:3 Analog FPV Goggle HUD inside the 84m Mega-Factory showing gantry crane, twin boilers, pipe arches, and ACRO AIR telemetry',
      altTr: '84m Mega-Fabrika içinde sarı vinç, ikiz kazanlar, boru kemerleri ve ACRO AIR telemetrisiyle 4:3 Analog FPV Gözlük',
      descKey: 'cap_2_desc'
    },
    {
      src: 'screenshots/v32_01_play_setup_modes.png',
      altEn: 'Flight Setup screen with Arena selection, 5 flight modes from Acro to 3D, and 5 handling presets from Freestyle Flow to Beginner',
      altTr: 'Arena seçimi, Acro ile 3D arasında 5 uçuş modu ve Freestyle Flow ile Beginner arasında 5 sürüş profili sunan Uçuş Kurulumu',
      descKey: 'cap_3_desc'
    },
    {
      src: 'screenshots/v32_02_tuning_presets_throttle.png',
      altEn: 'Garage and Betaflight Tuning panel showing 5 quick handling presets, 5 flight mode toggles, Airmode switch, and Throttle Mid and Expo sliders',
      altTr: '5 hızlı sürüş profili, 5 uçuş modu düğmesi, Airmode anahtarı ve Throttle Mid/Expo kaydırıcılarını gösteren Garaj ve Ayarlar paneli',
      descKey: 'cap_4_desc'
    },
    {
      src: 'screenshots/v32_06_pause_quick_modes.png',
      altEn: 'In-flight Pause menu featuring quick Flight Mode switcher bar and live Airmode toggle over the 4:3 analog goggle frame',
      altTr: '4:3 analog gözlük karesi üzerinde hızlı Uçuş Modu çubuğu ve canlı Airmode anahtarı sunan Uçuş Duraklatma menüsü',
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
      hero_title: 'Fly 480 Hz pure Acro freestyle.',
      hero_lede: 'Godot 4.8 Forward+ FPV simulator with 5 modes and 4-zone ground.',
      cta_download: 'Download v3.2.0',
      cta_source: 'Source on GitHub',
      cta_releases: 'All releases',
      captures_title: 'Captured live in Forward+ Vulkan',
      captures_lead: 'Six unedited 720p frames from v3.2.0 Windows x64.',
      cap_0_label: 'Water Tower & Rally Berm',
      cap_0_desc: 'Steel water tower, twin 2.8m flyable culvert rally berm, and anti-tiled gravel ground with ACRO AIR telemetry.',
      cap_1_label: 'Overpass & 4-Zone Ground',
      cap_1_desc: '4-tap dual-scale rotated PBR ground with procedural decals, concrete overpass, loading dock ramp, and Mega-Factory.',
      cap_2_label: '4:3 Analog Goggle (ACRO)',
      cap_2_desc: '4:3 analog goggle bezel inside the 84m Mega-Factory showing MAX7456 OSD, live sticks, and color-coded ACRO AIR badge.',
      cap_3_label: 'Play Setup: 5 Modes',
      cap_3_desc: 'Choose Acro, Acro Trainer, Horizon, Angle, or 3D Inverted alongside 5 handling presets before arming.',
      cap_4_label: 'Presets & Throttle Curve',
      cap_4_desc: 'One-click Freestyle Flow, Juicy/SBANG, Race Locked, Cinematic, and Beginner presets with Throttle Mid/Expo and Airmode.',
      cap_5_label: 'Pause Quick Mode Bar',
      cap_5_desc: 'Switch flight modes or toggle Airmode mid-session directly from the Pause modal or via M/Tab and F2 hotkeys.',
      flight_title: '480 Hz physics, 5 modes, and anti-tunneling',
      flight_lead: 'Pure Acro, Acro Trainer, Horizon, Angle, 3D Inverted, Airmode, Throttle Mid/Expo, and 45 m/s wall collision.',
      spec_mass: 'Weight',
      spec_twr: 'Thrust ratio',
      spec_tilt: 'Camera tilt',
      spec_fov: 'Lens FOV',
      ctrl_title: 'Pure Acro radios and 5 presets',
      ctrl_copy: 'RadioMaster, EdgeTX, OpenTX, and TBS stay pure Acro without CH6 auto-leveling, with 5 handling presets.',
      asset_title: '31 Blender 5.3 industrial assets',
      asset_copy: 'Mega-Factory, overpass, water tower, dock ramp, and culvert rally berm across 27 PBR textures.',
      vtx_caption: '4-tap anti-tiled ground with procedural decals, concrete overpass, and 96 verified colliders.',
      systems_title: 'Broad industrial complex and solid walls',
      systems_p1: '4-zone rotated PBR terrain blends wet asphalt, patched concrete, and rally gravel.',
      systems_p2: 'Backface colliders and CastMotionInto sweeps stop wall tunneling up to 162 km/h.',
      stat_modes: 'Flight modes',
      stat_models: 'Blender glb assets',
      stat_textures: '1024px PBR textures',
      bench_title: 'Radeon Vega 8 iGPU baseline',
      bench_lead: 'v3.1.0 standalone baseline (7730U, 720p); v3.2.0 protects 60+ FPS via 4-tap ground and raycast-prefiltered sweeps (--verify-visual).',
      th_preset: 'Preset',
      th_avg: 'Average',
      th_details: 'Notes',
      preset_med: 'Medium',
      notes_med: '64.9 FPS 1% low, 6.05 ms GPU, v3.1.0 baseline',
      preset_high: 'High native',
      notes_high: '45.8 FPS 1% low, 8.37 ms GPU, SSR, god-rays',
      preset_fsr: 'High FSR 80%',
      notes_fsr: '45.7 FPS 1% low, 8.24 ms GPU, AMD FSR 1.0',
      preset_ultra: 'Ultra SDFGI',
      notes_ultra: '18.9 FPS 1% low, 23.09 ms GPU, SDFGI, 2x MSAA',
      qa_xunit: 'xUnit core tests',
      qa_godot: 'Headless Godot checks',
      qa_colliders: 'Verified GLB colliders',
      dl_title: 'Download HOLY FPV v3.2.0',
      dl_lead: 'Portable Windows x64 zip, Godot 4.8 .NET Forward+ Vulkan (MIT).',
      rel_v3_title: 'v3.2.0 Windows x64',
      rel_v3_copy: 'Extract and fly:',
      rel_v1_title: 'Archive and source',
      rel_v1_copy: 'v3.1.0, v3.0.0, v2.0.0, v1.0.0-mvp, C# source, and Blender 5.3 files.',
      credit_omer: 'Creator, Game Director, and Project Lead',
      credit_agy: 'Physics, Flight Modes, Collision, VTX, Blender 3D, Shaders, Builder, UI, and QA',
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
      hero_title: '480 Hz saf Acro freestyle uç.',
      hero_lede: '5 uçuş modu, yüksek hızlı duvar çarpışma koruması ve 4 bölgeli zeminle Godot 4.8 Forward+ FPV simülatörü.',
      cta_download: 'v3.2.0 İndir',
      cta_source: 'GitHub Kaynak Kodu',
      cta_releases: 'Tüm Sürümler',
      captures_title: 'Forward+ Vulkan canlı görüntüler',
      captures_lead: 'v3.2.0 Windows x64 sürümünden düzenlenmemiş altı adet 720p oyun içi kare.',
      cap_0_label: 'Su Kulesi ve Ralli Seti',
      cap_0_desc: 'Çelik su kulesi, 2.8m ikiz tünelli ralli seti ve ACRO AIR telemetrisiyle 4 bölgeli tekrar etmeyen çakıl zemin.',
      cap_1_label: 'Üst Geçit ve 4 Bölgeli Zemin',
      cap_1_desc: '4 dokunuşlu çift ölçekli anti-tiled PBR zemin, prosedürel yağ/lastik izleri, beton üst geçit ve yükleme rampası.',
      cap_2_label: '4:3 Analog Gözlük (ACRO)',
      cap_2_desc: '84m Mega-Fabrika içinde 4:3 analog gözlük çerçevesi, MAX7456 OSD, canlı kumanda çubukları ve ACRO AIR göstergesi.',
      cap_3_label: 'Uçuş Kurulumu: 5 Mod',
      cap_3_desc: 'Kalkış öncesi Acro, Acro Trainer, Horizon, Angle veya 3D Inverted ile 5 hazır sürüş profilini tek ekrandan seçin.',
      cap_4_label: 'Profiller ve Gaz Eğrisi',
      cap_4_desc: 'Tek tıkla Freestyle Flow, Juicy/SBANG, Race Locked, Cinematic, Beginner profilleri, Throttle Mid/Expo ve Airmode.',
      cap_5_label: 'Duraklatma Hızlı Mod Çubuğu',
      cap_5_desc: 'Duraklatma ekranından veya uçuş sırasında M/Tab ve F2 tuşlarıyla 5 uçuş modu ve Airmode arasında anında geçin.',
      flight_title: '480 Hz fizik, 5 mod ve duvar koruması',
      flight_lead: 'Saf Acro varsayılanı, Acro Trainer, Horizon, Angle, 3D Inverted, Airmode, Throttle Mid/Expo ve 45 m/s duvar delme koruması.',
      spec_mass: 'Ağırlık',
      spec_twr: 'İtki oranı',
      spec_tilt: 'Kamera açısı',
      spec_fov: 'Lens FOV',
      ctrl_title: 'Saf Acro kumandalar ve 5 profil',
      ctrl_copy: 'RadioMaster, EdgeTX, OpenTX ve TBS kumandalar CH6 otomatik dengeleme olmadan saf Acro açılır; 5 sürüş profiliyle eşleşir.',
      asset_title: '31 Blender 5.3 endüstriyel model',
      asset_copy: 'Mega-Fabrika, beton üst geçit, su kulesi, yükleme rampası, ikiz tünelli ralli seti ve 27 adet BC7/S3TC PBR doku.',
      vtx_caption: 'Prosedürel yağ izi, lastik izi, helikopter pisti, beton üst geçit ve 96 doğrulanmış çarpıştırıcıyla 4 bölgeli zemin.',
      systems_title: 'Geniş endüstriyel kompleks ve sağlam duvarlar',
      systems_p1: '4 bölgeli döndürülmüş PBR zemin ıslak asfalt, yamalı beton ve ralli çakılını tekrar izi olmadan harmanlar.',
      systems_p2: 'Çift yüzlü trimesh çarpıştırıcılar ve CastMotionInto taraması 162 km/s hıza kadar duvar delmeyi önler.',
      stat_modes: 'Uçuş modu',
      stat_models: 'Blender glb varlığı',
      stat_textures: '1024px PBR doku',
      bench_title: 'Radeon Vega 8 iGPU referansı',
      bench_lead: 'Ryzen 7 7730U (1280x720, VSync kapalı) v3.1.0 referansı; v3.2.0 4 dokunuşlu zemin ve raycast ön filtreli taramayla 60+ FPS hedefini korur (--verify-visual ile yinelenebilir).',
      th_preset: 'Profil',
      th_avg: 'Ortalama',
      th_details: 'Ölçülen detaylar',
      preset_med: 'Medium',
      notes_med: '64.9 FPS %1 düşük, 6.05 ms GPU, v3.1.0 referansı',
      preset_high: 'High yerel',
      notes_high: '45.8 FPS %1 düşük, 8.37 ms GPU, SSR ve güneş huzmeleri',
      preset_fsr: 'High FSR 80%',
      notes_fsr: '45.7 FPS %1 düşük, 8.24 ms GPU, AMD FSR 1.0',
      preset_ultra: 'Ultra SDFGI',
      notes_ultra: '18.9 FPS %1 düşük, 23.09 ms GPU, SDFGI ve 2x MSAA',
      qa_xunit: 'xUnit çekirdek testi',
      qa_godot: 'Başlıksız Godot kontrolü',
      qa_colliders: 'Doğrulanmış GLB çarpıştırıcı',
      dl_title: 'HOLY FPV v3.2.0 İndir',
      dl_lead: 'MIT Lisansı ile Godot 4.8 .NET Forward+ Vulkan üzerinde taşınabilir Windows x64 arşivi.',
      rel_v3_title: 'v3.2.0 Windows x64',
      rel_v3_copy: 'Kurulum gerekmeden çıkarıp uçun:',
      rel_v1_title: 'Arşiv ve kaynak kod',
      rel_v1_copy: 'GitHub üzerinde v3.1.0, v3.0.0, v2.0.0 ve v1.0.0-mvp arşivleri, C# fizik kodları ve Blender 5.3 dosyaları.',
      credit_omer: 'Yaratıcı, Oyun Yönetmeni ve Proje Lideri',
      credit_agy: 'Fizik, Uçuş Modları, Çarpışma, VTX, Blender 3B, Shader, Pist Editörü, Arayüz ve QA',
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
