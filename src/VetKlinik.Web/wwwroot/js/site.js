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
});
