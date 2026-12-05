$(function () {
    function imprimir() {
        $("body").addClass("imprimir-comprobante");
        window.print();
        $("body").removeClass("imprimir-comprobante");
    }

    $("#btnImprimirComprobante").on("click", imprimir);

    $("#btnFiltrarComprobantes").on("click", function () {
        var desde = $("#filtroDesde").val();
        var hasta = $("#filtroHasta").val();
        var tipo = $("#filtroTipo").val();
        var visibles = 0;

        if (desde && hasta && hasta < desde) {
            $("#errorFechas").text("La fecha «Hasta» no puede ser anterior a «Desde».");
            return;
        }

        $("#errorFechas").text("");

        $("#tablaComprobantes tbody tr[data-numero]").each(function () {
            var fila = $(this);
            var fecha = fila.attr("data-fecha");
            var mostrar = (!desde || fecha >= desde) && (!hasta || fecha <= hasta) && (!tipo || fila.attr("data-tipo") === tipo);

            fila.toggleClass("d-none", !mostrar);

            if (mostrar) {
                visibles++;
            }
        });

        $("#filaVacia").toggleClass("d-none", visibles > 0);
    });

    if ($("#btnImprimirComprobante").attr("data-imprimir") === "true") {
        imprimir();
    }
});
