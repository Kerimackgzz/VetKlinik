// İstemci tarafı doğrulama: Türkçe ondalık ayırıcı (virgül) desteği.
// Sunucu tr-TR kültürüyle çalıştığı için "4,25" gibi değerler hem istemcide hem sunucuda geçerli sayılır.
(function ($) {
    if (!$ || !$.validator) return;

    function sayiyaCevir(deger) {
        return parseFloat(String(deger).replace(/\./g, '').replace(',', '.'));
    }

    // Nokta binlik ayırıcıdır ("1.250,5"); "48.5" yazılırsa sunucu bunu 485 okuyacağı için reddedilir.
    $.validator.methods.number = function (value, element) {
        return this.optional(element) || /^-?\d+(?:,\d+)?$/.test(value) || /^-?\d{1,3}(?:\.\d{3})+(?:,\d+)?$/.test(value);
    };

    $.validator.methods.range = function (value, element, param) {
        if (this.optional(element)) return true;
        var sayi = sayiyaCevir(value);
        return sayi >= param[0] && sayi <= param[1];
    };

    // Haftalık plan tablosu: "Açık" işaretli günde saat zorunludur ve bitiş başlangıçtan sonra olmalıdır.
    // (Kapalı günlerin saat kutuları pasif olduğu için doğrulamaya girmez.)
    function satirAcikMi(element) {
        return $(element).closest('tr').find('.vk-plan-acik').is(':checked');
    }
    $.validator.addMethod('vkplangerekli', function (value, element) {
        return !satirAcikMi(element) || value.length > 0;
    });
    $.validator.addMethod('vkplansonra', function (value, element) {
        var bas = $(element).closest('tr').find('.vk-plan-bas').val();
        return !satirAcikMi(element) || !bas || !value || value > bas;   // "HH:mm" metinleri doğrudan karşılaştırılabilir
    });
    $.validator.unobtrusive.adapters.addBool('vkplangerekli');
    $.validator.unobtrusive.adapters.addBool('vkplansonra');

    $.extend($.validator.messages, {
        required: "Bu alan zorunludur.",
        email: "Geçerli bir e-posta adresi giriniz.",
        number: "Geçerli bir sayı giriniz.",
        date: "Geçerli bir tarih giriniz."
    });
})(window.jQuery);
