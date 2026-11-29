// jQuery Validation varsayılan olarak ondalık ayırıcı olarak nokta (750.50) bekler.
// Uygulama tr-TR kültüründe çalıştığı için sunucu virgül (750,50) bekler.
// Bu dosya istemci tarafını da virgülü kabul edecek şekilde ayarlar.
(function ($) {
    if (!$ || !$.validator) return;

    function sayiyaCevir(deger) {
        // "1.250,50" → 1250.50   |   "750,5" → 750.5   |   "750" → 750
        return parseFloat(String(deger).replace(/\./g, '').replace(',', '.'));
    }

    $.validator.methods.number = function (value, element) {
        return this.optional(element) || /^-?\d{1,3}(\.\d{3})*(,\d+)?$|^-?\d+(,\d+)?$/.test(value);
    };

    $.validator.methods.range = function (value, element, param) {
        var v = sayiyaCevir(value);
        return this.optional(element) || (v >= param[0] && v <= param[1]);
    };

    $.validator.methods.min = function (value, element, param) {
        return this.optional(element) || sayiyaCevir(value) >= param;
    };

    $.validator.methods.max = function (value, element, param) {
        return this.optional(element) || sayiyaCevir(value) <= param;
    };
})(window.jQuery);
