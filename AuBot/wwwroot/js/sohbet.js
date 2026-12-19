(() => {
    const sohbetAlani = document.getElementById("sohbetAlani");
    const tarihSecici = document.getElementById("sohbetTarihSecici");
    const btnTariheGit = document.getElementById("btnTariheGit");
    const btnSohbetSifirla = document.getElementById("btnSohbetSifirla");
    const aktifBaglamRozeti = document.getElementById("aktifBaglamRozeti");
    const botDurumMetni = document.getElementById("botDurumMetni");
    const btnYardim = document.getElementById("btnYardim");

    if (!sohbetAlani) return;

    // Botun son adımından gelen aktif durum bilgisi
    const durum = {
        seciliTarih: tarihSecici?.value || null,
        seciliOgun: "Ogle",
        yukleniyor: false
    };

    function saatMetni() {
        return new Date().toLocaleTimeString("tr-TR", { hour: "2-digit", minute: "2-digit" });
    }

    function htmlKacis(metin) {
        if (metin === null || metin === undefined) return "";
        return String(metin)
            .replace(/&/g, "&amp;")
            .replace(/</g, "&lt;")
            .replace(/>/g, "&gt;")
            .replace(/"/g, "&quot;")
            .replace(/'/g, "&#39;");
    }

    function enAltaKaydir() {
        sohbetAlani.scrollTop = sohbetAlani.scrollHeight;
    }

    function oncekiButonlariPasifYap() {
        sohbetAlani.querySelectorAll(".bot-secenek-btn").forEach((btn) => {
            btn.disabled = true;
            btn.classList.add("opacity-50");
        });
    }

    // Mesajdaki e-posta adresini (Yardım) ve giriş adresini tıklanabilir bağlantıya çevirir
    function baglantilariEkle(html) {
        return html
            .replace(/([\w.+-]+@[\w-]+\.[\w.]+)/g, '<a href="mailto:$1">$1</a>')
            .replace("/Hesap/Giris", '<a href="/Hesap/Giris">Giriş Yap</a>');
    }

    function butonStili(kod) {
        if (kod.startsWith("puanla_")) return "btn-outline-dark";
        if (kod.startsWith("puan_")) return "btn-warning";
        switch (kod) {
            case "aksam":
                return "btn-outline-info text-dark";
            case "ogle":
            case "bugun_ogle":
                return "btn-outline-warning text-dark";
            case "vejetaryen":
                return "btn-outline-success";
            case "puanlama":
                return "btn-outline-primary";
            case "yardim":
                return "btn-outline-secondary";
            default:
                return "btn-outline-primary";
        }
    }

    function ogunIkonu(ogun) {
        if (ogun === "Aksam" || ogun === 2) return "🌙";
        if (ogun === "Vejetaryen" || ogun === 3) return "🥗";
        return "☀️";
    }

    function kullaniciMesajiEkle(metin) {
        const satir = document.createElement("div");
        satir.className = "mesaj-satir kullanici";
        satir.innerHTML = `
            <div class="mesaj-balon">
                <div class="fw-semibold">${htmlKacis(metin)}</div>
                <div class="mesaj-zaman text-end">${saatMetni()}</div>
            </div>
        `;
        sohbetAlani.appendChild(satir);
        enAltaKaydir();
    }

    function yaziyorGoster() {
        const satir = document.createElement("div");
        satir.className = "mesaj-satir bot";
        satir.id = "botYaziyorGostergesi";
        satir.innerHTML = `
            <div class="bot-mini-avatar" aria-hidden="true">🤖</div>
            <div class="mesaj-balon py-2 px-3">
                <div class="d-flex align-items-center gap-2 text-muted small">
                    <span class="yaziyor-noktalar"><span></span><span></span><span></span></span>
                    <span>Aü Bot yanıt hazırlıyor...</span>
                </div>
            </div>
        `;
        sohbetAlani.appendChild(satir);
        enAltaKaydir();
    }

    function yaziyorGizle() {
        const el = document.getElementById("botYaziyorGostergesi");
        if (el) el.remove();
    }

    function menuKartiOlustur(menu) {
        if (!menu || !menu.menuBulundu) return "";

        if (menu.tatilMi) {
            const aciklama = menu.aciklama || "Bu tarih için yemekhane hizmeti verilmemektedir.";
            return `
                <div class="alert alert-warning mb-0 mt-2 py-2 px-3 small">
                    <strong>🚫 Resmi Tatil / Hizmet Dışı:</strong> ${htmlKacis(aciklama)}
                </div>
            `;
        }

        const yemekler = Array.isArray(menu.yemekler) ? menu.yemekler : [];
        if (yemekler.length === 0) return "";

        const satirlarHtml = yemekler.map((y) => {
            const kaloriHtml = y.kalori != null
                ? `<span class="badge bg-white text-dark border">${htmlKacis(y.kalori)} kkal</span>`
                : `<span class="badge bg-light text-muted border">—</span>`;

            const puanHtml = y.ortalamaPuan != null && y.degerlendirmeSayisi > 0
                ? `<span class="badge bg-warning text-dark">⭐ ${Number(y.ortalamaPuan).toFixed(1)} (${y.degerlendirmeSayisi})</span>`
                : "";

            return `
                <div class="bot-yemek-satir">
                    <div>
                        <div class="small text-muted" style="font-size: 0.74rem;">${htmlKacis(y.kategoriAdi || `${y.sira}. Çeşit`)}</div>
                        <a href="/Yemekler/Detay/${encodeURIComponent(y.yemekId)}" class="fw-semibold text-dark text-decoration-none">
                            ${htmlKacis(y.ad)}
                        </a>
                    </div>
                    <div class="d-flex align-items-center gap-1 flex-shrink-0">
                        ${puanHtml}
                        ${kaloriHtml}
                    </div>
                </div>
            `;
        }).join("");

        const toplamKaloriHtml = menu.toplamKalori != null
            ? `<div class="bg-white border-top px-3 py-2 d-flex justify-content-between align-items-center small">
                    <span class="text-muted fw-semibold">Toplam Enerji</span>
                    <span class="badge bg-success fs-6">${htmlKacis(menu.toplamKalori)} kkal</span>
               </div>`
            : "";

        return `
            <div class="bot-menu-kart mt-2">
                ${satirlarHtml}
                ${toplamKaloriHtml}
            </div>
        `;
    }

    function botMesajiEkle(yanit) {
        const satir = document.createElement("div");
        satir.className = "mesaj-satir bot";

        const mesajSatirlari = baglantilariEkle(htmlKacis(yanit.mesaj || "").replace(/\n/g, "<br>"));
        const menuHtml = menuKartiOlustur(yanit.menu);

        const balon = document.createElement("div");
        balon.className = "mesaj-balon";
        balon.innerHTML = `
            <div class="fw-bold text-primary mb-1">${htmlKacis(yanit.baslik || "Aü Bot")}</div>
            <div class="small text-secondary">${mesajSatirlari}</div>
            ${menuHtml}
        `;

        // Seçenek butonlarını dinamik olarak ekle
        const butonlar = Array.isArray(yanit.secenekButonlari) ? yanit.secenekButonlari : [];
        if (butonlar.length > 0) {
            const butonKapsayici = document.createElement("div");
            butonKapsayici.className = "bot-secenekler";

            butonlar.forEach((b) => {
                const btn = document.createElement("button");
                btn.type = "button";
                btn.className = `btn btn-sm bot-secenek-btn ${butonStili(b.kod)}`;
                btn.textContent = b.etiket;
                btn.addEventListener("click", () => {
                    adimGonder(b.kod, b.etiket);
                });
                butonKapsayici.appendChild(btn);
            });

            balon.appendChild(butonKapsayici);
        }

        const zamanDiv = document.createElement("div");
        zamanDiv.className = "mesaj-zaman text-end text-muted";
        zamanDiv.textContent = saatMetni();
        balon.appendChild(zamanDiv);

        satir.innerHTML = `<div class="bot-mini-avatar" aria-hidden="true">🤖</div>`;
        satir.appendChild(balon);
        sohbetAlani.appendChild(satir);
        enAltaKaydir();
    }

    function hataMesajiEkle(baslik, detay) {
        const satir = document.createElement("div");
        satir.className = "mesaj-satir bot";
        satir.innerHTML = `
            <div class="bot-mini-avatar bg-danger" aria-hidden="true">⚠️</div>
            <div class="mesaj-balon border-danger-subtle">
                <div class="fw-bold text-danger mb-1">${htmlKacis(baslik)}</div>
                <div class="small text-muted">${htmlKacis(detay)}</div>
                <div class="bot-secenekler">
                    <button type="button" class="btn btn-sm btn-outline-primary bot-secenek-btn" id="btnTekrarDene">
                        🔄 Tekrar Dene
                    </button>
                </div>
            </div>
        `;
        sohbetAlani.appendChild(satir);
        const btn = satir.querySelector("#btnTekrarDene");
        if (btn) {
            btn.addEventListener("click", () => adimGonder("bugun_ogle", null, null, true));
        }
        enAltaKaydir();
    }

    function ustRozetiGuncelle(yanit) {
        if (yanit.seciliTarih) {
            durum.seciliTarih = yanit.seciliTarih;
            if (tarihSecici) tarihSecici.value = yanit.seciliTarih;
        }
        if (yanit.seciliOgun) {
            durum.seciliOgun = yanit.seciliOgun;
        }
        if (aktifBaglamRozeti) {
            const ikon = ogunIkonu(yanit.seciliOgun);
            const tarihYazi = yanit.formatliTarih || yanit.seciliTarih || "Bugün";
            const ogunYazi = yanit.seciliOgunAdi || "Öğle";
            aktifBaglamRozeti.textContent = `📅 ${tarihYazi} · ${ikon} ${ogunYazi}`;
        }
    }

    async function adimGonder(secenek, kullaniciEtiketi = null, ozelTarih = null, sessizBaslangic = false) {
        if (durum.yukleniyor) return;
        durum.yukleniyor = true;

        oncekiButonlariPasifYap();

        if (!sessizBaslangic && kullaniciEtiketi) {
            kullaniciMesajiEkle(kullaniciEtiketi);
        }

        if (botDurumMetni) botDurumMetni.textContent = "Yanıt hazırlanıyor...";
        yaziyorGoster();

        try {
            const govde = {
                secenek: secenek,
                tarih: ozelTarih || durum.seciliTarih,
                ogun: durum.seciliOgun
            };

            const response = await fetch("/api/bot/adim", {
                method: "POST",
                headers: {
                    "Content-Type": "application/json",
                    "Accept": "application/json"
                },
                body: JSON.stringify(govde)
            });

            yaziyorGizle();

            if (!response.ok) {
                if (response.status === 404) {
                    hataMesajiEkle(
                        "Bot API Uç Noktası Henüz Aktif Değil (404)",
                        "/api/bot/adim servisi (BotServisi) main dalına birleştirildiğinde sohbet botu otomatik olarak yanıt vermeye başlayacaktır."
                    );
                } else {
                    hataMesajiEkle(
                        `Sunucu Hatası (${response.status})`,
                        "Menü bilgisi alınırken beklenmeyen bir hata oluştu. Lütfen tekrar deneyin."
                    );
                }
                return;
            }

            const yanit = await response.json();
            ustRozetiGuncelle(yanit);
            botMesajiEkle(yanit);
        } catch (err) {
            yaziyorGizle();
            hataMesajiEkle(
                "Bağlantı Hatası",
                "Sunucuya ulaşılamadı. Uygulamanın çalıştığından emin olup tekrar deneyin."
            );
        } finally {
            durum.yukleniyor = false;
            if (botDurumMetni) botDurumMetni.textContent = "Çevrimiçi · Seçenek tabanlı menü asistanı";
        }
    }

    // Tarih seçici ile doğrudan güne gitme
    if (btnTariheGit && tarihSecici) {
        btnTariheGit.addEventListener("click", () => {
            if (!tarihSecici.value) return;
            adimGonder("tarih_sec", `📅 ${tarihSecici.value} Menüsünü Göster`, tarihSecici.value);
        });
    }

    // Üst çubuktaki sabit Yardım butonu (ekip iletişim e-postasını gösterir)
    if (btnYardim) {
        btnYardim.addEventListener("click", () => adimGonder("yardim", "🆘 Yardım"));
    }

    // Sohbeti sıfırla
    if (btnSohbetSifirla) {
        btnSohbetSifirla.addEventListener("click", () => {
            sohbetAlani.innerHTML = "";
            durum.seciliTarih = null;
            durum.seciliOgun = "Ogle";
            adimGonder("bugun_ogle", null, null, true);
        });
    }

    // Sayfa açılışında varsayılan olarak Bugünün Öğle Menüsü adımını çek
    adimGonder("bugun_ogle", null, null, true);
})();
