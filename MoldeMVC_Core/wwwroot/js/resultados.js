$(function () {
    $(".filtro-resultados").on("change", function () {
        var turno = $("#filtroHorario").val();
        var viaje = $("#filtroViaje").val();
        var visibles = 0;

        $(".vuelo-card").each(function () {
            var tarjeta = $(this);
            var mostrar = (!turno || tarjeta.attr("data-turno") === turno) && (!viaje || tarjeta.attr("data-viaje") === viaje);

            tarjeta.toggleClass("d-none", !mostrar);

            if (mostrar) {
                visibles++;
            }
        });

        $("#sinResultados").toggleClass("d-none", visibles > 0);
    });

    $(".btn-detalles").on("click", function () {
        var boton = $(this);
        var detalle = $("#" + boton.attr("data-detalle"));

        detalle.toggleClass("d-none");

        var oculto = detalle.hasClass("d-none");
        boton.attr("aria-expanded", oculto ? "false" : "true");
        boton.text(oculto ? "Ver detalles" : "Ocultar detalles");
    });
});
