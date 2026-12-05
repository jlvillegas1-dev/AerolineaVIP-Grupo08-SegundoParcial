$(function () {
    $("#btnActualizar").on("click", function () {
        $(this).prop("disabled", true).text("Actualizando disponibilidad…");
        $(".mapa-consulta").css("opacity", ".5");
        window.location.reload();
    });
});
