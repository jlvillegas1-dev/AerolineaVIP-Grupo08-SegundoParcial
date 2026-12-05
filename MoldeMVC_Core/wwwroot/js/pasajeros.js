$(function () {
    var formulario = $("#formPasajeros");
    var regresando = false;

    if (formulario.length === 0) {
        return;
    }

    $("#btnRegresarAsientos").on("click", function () {
        regresando = true;
    });

    formulario.on("submit", function (evento) {
        if (regresando) {
            return;
        }

        var documentos = [];
        var error = "";

        $(".bloque-pasajero").each(function () {
            var bloque = $(this);
            var numero = bloque.attr("data-pasajero");
            var tipo = bloque.find(".campo-tipo").val();
            var documento = String(bloque.find(".campo-documento").val()).trim();

            if (error !== "") {
                return;
            }

            if (tipo === "CEDULA" && documento !== "" && !validarCedulaJS(documento)) {
                error = "Pasajero " + numero + ": cédula inválida " + documento;
            } else if (documento !== "" && documentos.indexOf(tipo + "-" + documento) !== -1) {
                error = "Pasajero " + numero + ": este documento ya está registrado para otro pasajero de esta reserva.";
            }

            documentos.push(tipo + "-" + documento);
        });

        if (error !== "") {
            evento.preventDefault();
            alert(error);
        }
    });
});
