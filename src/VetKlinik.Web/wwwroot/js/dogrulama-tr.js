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

    $.extend($.validator.messages, {
        required: "Bu alan zorunludur.",
        email: "Geçerli bir e-posta adresi giriniz.",
        number: "Geçerli bir sayı giriniz.",
        date: "Geçerli bir tarih giriniz."
    });
})(window.jQuery);
