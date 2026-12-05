$(function () {
    var formulario = $("#formConfirmar");
    var enviando = false;
    var modificando = false;

    if (formulario.length === 0) {
        return;
    }

    $("#btnModificar").on("click", function () {
        modificando = true;
    });

    formulario.on("submit", function () {
        if (modificando) {
            return true;
        }

        if ($.fn.valid && !formulario.valid()) {
            return false;
        }

        if (enviando) {
            return false;
        }

        enviando = true;
        $(".btn-confirmar").addClass("disabled");
        return true;
    });
});
