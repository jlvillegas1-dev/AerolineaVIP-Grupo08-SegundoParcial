$(function () {
    $(".btn-consultar").on("click", function () {
        var boton = $(this);
        var tabla = $("#" + boton.attr("data-tabla"));
        var texto = String($("#" + boton.attr("data-buscar")).val()).trim().toLowerCase();
        var filtro = $("#" + boton.attr("data-filtro")).val();
        var visibles = 0;

        tabla.find("tbody tr[data-texto]").each(function () {
            var fila = $(this);
            var mostrar = (!texto || fila.attr("data-texto").toLowerCase().indexOf(texto) !== -1) &&
                (!filtro || fila.attr("data-filtro").split(" ").indexOf(filtro) !== -1);

            fila.toggleClass("d-none", !mostrar);

            if (mostrar) {
                visibles++;
            }
        });

        tabla.find(".fila-vacia").toggleClass("d-none", visibles > 0);
    });

    $(".btn-historial").on("click", function () {
        var boton = $(this);
        var fila = boton.closest("tr");

        $("#mensajeHistorial")
            .text("Historial de " + fila.find("td").first().text() + ": " + boton.attr("data-historial") + ".")
            .removeClass("d-none");
    });
});
