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
});
