$(function () {
    function errorRango(desde, hasta, maximo) {
        if (!desde || !hasta) {
            return "Las fechas desde y hasta son obligatorias.";
        }

        if (hasta < desde) {
            return "La fecha hasta no puede ser anterior a la fecha desde.";
        }

        if ((new Date(hasta) - new Date(desde)) / 86400000 > maximo) {
            return "El rango no puede superar " + maximo + " días.";
        }

        return "";
    }

    $("#formFiltro").on("submit", function () {
        var error = errorRango($("#filtroDesde").val(), $("#filtroHasta").val(), 366);
        $("#errorRango").text(error);
        return error === "";
    });

    $("#formGenerar").on("submit", function () {
        var formulario = $(this);
        var desde = formulario.find("input[name='fechaDesde']").val();
        var hasta = formulario.find("input[name='fechaHasta']").val();
        var error = errorRango(desde, hasta, Number(formulario.attr("data-maximo")));

        if (error === "" && desde < formulario.attr("data-minimo")) {
            error = "Para generar vuelos la fecha desde debe ser desde el " + formulario.attr("data-minimo-texto") + " (7 días de anticipación).";
        }

        $("#errorGenerar").text(error);
        return error === "";
    });
});
