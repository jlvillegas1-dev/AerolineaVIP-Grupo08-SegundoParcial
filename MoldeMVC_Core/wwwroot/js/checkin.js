$(function () {
    var formulario = $("#formCheckIn");

    formulario.on("submit", function () {
        if ($.fn.valid && !formulario.valid()) {
            return false;
        }

        $("#codigoReserva").val(String($("#codigoReserva").val()).trim().toUpperCase());
        $("#btnBuscar").prop("disabled", true).text("Buscando reserva…");
        return true;
    });

    $("#btnImprimirPase").on("click", function () {
        window.print();
    });
});
