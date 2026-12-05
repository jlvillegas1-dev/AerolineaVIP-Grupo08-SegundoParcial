$(function () {
    var formulario = $("#formUsuario");

    formulario.on("submit", function (evento) {
        if (formulario.attr("data-validar-cedula") !== "true") {
            return;
        }

        var cedula = String($("#PhoneNumber").val()).trim();

        if (!validarCedulaJS(cedula)) {
            evento.preventDefault();
            alert("Cédula inválida " + cedula);
        }
    });
});
