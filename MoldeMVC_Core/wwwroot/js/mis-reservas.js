$(function () {
    $("#btnFiltrarReservas").on("click", function () {
        var desde = $("#filtroDesde").val();
        var hasta = $("#filtroHasta").val();
        var estado = $("#filtroEstado").val();
        var visibles = 0;

        if (desde && hasta && hasta < desde) {
            $("#errorFechas").text("La fecha «Hasta» no puede ser anterior a «Desde».");
            return;
        }

        $("#errorFechas").text("");

        $("#tablaReservas tbody tr[data-codigo]").each(function () {
            var fila = $(this);
            var fecha = fila.attr("data-fecha");
            var mostrar = (!desde || fecha >= desde) && (!hasta || fecha <= hasta) && (!estado || fila.attr("data-estado") === estado);

            fila.toggleClass("d-none", !mostrar);

            if (mostrar) {
                visibles++;
            }
        });

        $("#filaVacia").toggleClass("d-none", visibles > 0);
    });
});
