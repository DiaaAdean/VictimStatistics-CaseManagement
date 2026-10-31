(function () {
    'use strict';

    function toAsciiDigits(value) {
        return value.replace(/[٠-٩۰-۹]/g, function (digit) {
            var code = digit.charCodeAt(0);
            return String(code >= 0x06f0 ? code - 0x06f0 : code - 0x0660);
        });
    }

    function normalizeInput(event) {
        var input = event.target;
        if (input instanceof HTMLInputElement
            && (input.inputMode === 'numeric' || input.type === 'number')) {
            input.value = toAsciiDigits(input.value);
        }
    }

    document.addEventListener('input', normalizeInput, true);
    document.addEventListener('submit', function (event) {
        event.target.querySelectorAll('input[inputmode="numeric"], input[type="number"]').forEach(function (input) {
            input.value = toAsciiDigits(input.value);
        });
    }, true);
}());
