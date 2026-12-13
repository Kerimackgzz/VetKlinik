// Sitenin genel JavaScript kodları (jQuery).
$(function () {

    // ---- Haftalık plan tablosu: "Açık" işaretli olmayan günün saat kutuları pasif olur ----
    function planSatiriniGuncelle(kutu) {
        var acik = $(kutu).is(':checked');
        $(kutu).closest('tr').find('.vk-plan-saat').prop('disabled', !acik).toggleClass('bg-light', !acik);
    }
    $('.vk-plan-acik').each(function () { planSatiriniGuncelle(this); })
                      .on('change', function () { planSatiriniGuncelle(this); });

    // ---- Hekim formu: yalnızca seçilen kliniğin hizmetleri listelenir ----
    var $klinik = $('#vetKlinik');
    function hizmetleriSuz() {
        var klinikId = $klinik.val();
        $('.vk-hizmet-secim').each(function () {
            var uygun = klinikId && String($(this).data('klinik')) === klinikId;
            $(this).toggle(!!uygun);
            // Başka kliniğe ait hizmet gizlenince seçimi de kaldırılır (sunucu bunu zaten reddeder).
            if (!uygun) $(this).find('input').prop('checked', false);
        });
        $('#hizmetIpucu').text(klinikId ? 'Yalnızca seçilen kliniğin hizmetleri gösterilir.' : 'Hizmetleri görmek için önce klinik seçiniz.');
    }
    if ($klinik.length) {
        hizmetleriSuz();
        $klinik.on('change', hizmetleriSuz);
    }

    // ---- Evcil hayvan formu: fotoğraf önizleme ve istemci tarafı dosya kontrolü ----
    $('#fotoDosya').on('change', function () {
        var dosya = this.files && this.files[0];
        var $hata = $('span[data-valmsg-for="Fotograf"]');
        $hata.text('');
        if (!dosya) return;
        if (!/\.(jpe?g|png|webp)$/i.test(dosya.name)) {
            $hata.text('Yalnızca JPG, PNG veya WEBP fotoğraf yüklenebilir.').addClass('field-validation-error');
            this.value = '';
            return;
        }
        if (dosya.size > 2 * 1024 * 1024) {
            $hata.text('Fotoğraf en fazla 2 MB olabilir.').addClass('field-validation-error');
            this.value = '';
            return;
        }
        var okuyucu = new FileReader();
        okuyucu.onload = function (e) { $('#fotoOnizleme').attr('src', e.target.result).removeClass('d-none'); };
        okuyucu.readAsDataURL(dosya);
    });

    // ---- Aşı formu: "+1 ay / +6 ay / +1 yıl" ile sonraki doz tarihini doldurur ----
    $('.vk-doz-ekle').on('click', function () {
        var yapildi = $('#YapildigiTarih').val();
        if (!yapildi) return;
        var t = new Date(yapildi + 'T00:00:00');
        t.setMonth(t.getMonth() + parseInt($(this).data('ay'), 10));
        var ay = String(t.getMonth() + 1).padStart(2, '0'), gun = String(t.getDate()).padStart(2, '0');
        $('#SonrakiDozTarihi').val(t.getFullYear() + '-' + ay + '-' + gun).trigger('change');
    });

    // ---- Onay isteyen formlar (ör. randevu iptali) ----
    $('form.vk-onay-iste').on('submit', function (e) {
        if (!window.confirm($(this).data('onay-mesaji'))) e.preventDefault();
    });

    // ---- Randevu formu: hekim listesini hizmete göre süz, uygun saatleri AJAX ile getir ----
    var $hizmet = $('#rdvHizmet'), $tarih = $('#rdvTarih'), $hekim = $('#rdvHekim'), $saat = $('#rdvSaat'), $liste = $('#uygunSaatler');

    function hekimleriSuz() {
        var hizmetId = $hizmet.val();
        $hekim.find('option[data-hizmetler]').each(function () {
            var verebilir = !hizmetId || String($(this).data('hizmetler')).split(',').indexOf(hizmetId) >= 0;
            $(this).prop('hidden', !verebilir).prop('disabled', !verebilir);
        });
        if ($hekim.find('option:selected').prop('disabled')) $hekim.val('');
    }

    function saatSecildi($dugme) {
        $liste.find('.vk-slot').removeClass('active').attr('aria-pressed', 'false');
        $dugme.addClass('active').attr('aria-pressed', 'true');
        $hekim.val(String($dugme.data('hekim'))).trigger('change');
        $saat.val($dugme.data('saat')).trigger('change');
    }

    function uygunSaatleriGetir() {
        var hizmetId = $hizmet.val(), tarih = $tarih.val();
        if (!hizmetId || !tarih) return;
        $liste.html('<p class="text-muted mb-0"><span class="spinner-border spinner-border-sm"></span> Yükleniyor...</p>');

        var parametreler = { hizmetId: hizmetId, tarih: tarih, evcilHayvanId: $('#rdvHayvan').val() || '' };
        if ($liste.data('randevu')) parametreler.randevuId = $liste.data('randevu');
        $.getJSON($liste.data('url'), parametreler)
            .done(function (hekimler) {
                $liste.empty();
                if (!hekimler.length) {
                    $liste.append($('<p class="text-muted mb-0">').text('Bu gün için uygun saat bulunamadı. Başka bir gün deneyiniz.'));
                    return;
                }
                $.each(hekimler, function (_, h) {
                    var $blok = $('<div class="mb-3">');
                    $blok.append($('<div class="fw-semibold mb-1">').text((h.unvan ? h.unvan + ' ' : '') + h.adSoyad));
                    var $saatler = $('<div class="d-flex flex-wrap gap-1">');
                    $.each(h.saatler, function (_, s) {
                        // .text() kullanılır: sunucudan gelen veri HTML olarak yorumlanmaz
                        $('<button type="button" class="btn btn-sm btn-outline-primary vk-slot" aria-pressed="false">')
                            .text(s).data('hekim', h.veterinerId).data('saat', s)
                            .on('click', function () { saatSecildi($(this)); })
                            .appendTo($saatler);
                    });
                    $liste.append($blok.append($saatler));
                });
            })
            .fail(function () {
                $liste.html('<p class="text-danger mb-0">Uygun saatler yüklenemedi.</p>');
            });
    }

    if ($hizmet.length) {
        hekimleriSuz();
        uygunSaatleriGetir();
        $hizmet.on('change', function () { hekimleriSuz(); uygunSaatleriGetir(); });
        $tarih.on('change', uygunSaatleriGetir);
        $('#rdvHayvan').on('change', uygunSaatleriGetir);
    }

    // ---- Panoya kopyala (API anahtarı) ----
    $('.vk-kopyala').on('click', function () {
        var $alan = $($(this).data('hedef')), $btn = $(this);
        navigator.clipboard.writeText($alan.val()).then(function () {
            $btn.html('<i class="bi bi-check" aria-hidden="true"></i> Kopyalandı');
        });
    });
});
