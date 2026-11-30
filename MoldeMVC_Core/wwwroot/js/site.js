// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

// Write your JavaScript code.

function validarCedulaJS(cedula) {
    if (!cedula || cedula.length !== 10 || isNaN(cedula)) {
        return false;
    }

    var sum = 0;
    for (var i = 0; i < 9; i++) {
        var digit = parseInt(cedula[i]);

        if (i % 2 === 0) {
            var multiplied = digit * 2;
            sum += (multiplied > 9) ? multiplied - 9 : multiplied;
        } else {
            sum += digit;
        }
    }

    var lastDigit = parseInt(cedula[9]);
    var modulo = sum % 10;

    return (modulo === 0 && lastDigit === 0) || (10 - modulo === lastDigit);
}
