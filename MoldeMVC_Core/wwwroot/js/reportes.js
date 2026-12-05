$(function () {
    $("#formReportes").on("submit", function () {
        var desde = $("#fechaDesde").val();
        var hasta = $("#fechaHasta").val();
        var error = "";

        if (!desde || !hasta) {
            error = "Las fechas desde y hasta son obligatorias.";
        } else if (hasta < desde) {
            error = "La fecha hasta no puede ser anterior a la fecha desde.";
        } else if ((new Date(hasta) - new Date(desde)) / 86400000 > 366) {
            error = "El rango no puede superar 366 días.";
        }

        $("#errorFiltros").text(error);
        return error === "";
    });

    $("#btnImprimirReporte").on("click", function () {
        window.print();
    });
});
