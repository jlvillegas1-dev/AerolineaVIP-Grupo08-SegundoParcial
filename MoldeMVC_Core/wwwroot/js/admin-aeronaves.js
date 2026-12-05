$(function () {
    var selector = $("#estadoOperativo");

    function mensaje(clase, texto) {
        $("#mensajeAeronave").attr("class", texto ? "alert " + clase : "alert d-none").text(texto);
    }

    selector.on("change", function () {
        var proximos = Number(selector.attr("data-proximos"));

        if (selector.val() === "NO_DISPONIBLE" && proximos > 0) {
            mensaje("alert-warning", "La aeronave tiene " + proximos + " vuelos asignados próximamente. Revise la programación antes de marcarla como no disponible.");
        } else {
            mensaje("", "");
        }
    });

    $("#formAeronave").on("submit", function () {
        var matricula = $("#matricula");
        matricula.val(String(matricula.val()).trim().toUpperCase());
    });
});
