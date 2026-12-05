$(function () {
    var motivo = $("#motivo");

    if (motivo.length === 0) {
        return;
    }

    motivo.on("input", function () {
        $("#contadorMotivo").text(motivo.val().length);
    });

    $("#btnSolicitarCancelacion").on("click", function () {
        var largo = String(motivo.val()).trim().length;
        var error = largo < 10 || largo > 300 ? "El motivo debe tener entre 10 y 300 caracteres." : "";

        $("#errorMotivo").text(error);
        motivo.toggleClass("is-invalid", error !== "");

        if (error === "") {
            bootstrap.Modal.getOrCreateInstance(document.getElementById("modalCancelacion")).show();
        }
    });

    $("#btnConfirmarCancelacion").on("click", function () {
        $(this).prop("disabled", true).text("Procesando solicitud…");
        $("#btnCerrarModal").prop("disabled", true);
        $("#formCancelacion").submit();
    });
});
