$(function () {
    var formulario = $("#formPasajero");

    formulario.on("submit", function (evento) {
        var tipo = $("#tipoDocumento_codigo").val();
        var cedula = String($("#numeroDocumento").val()).trim();
        var original = formulario.attr("data-documento-original");

        if (tipo === "CEDULA" && cedula !== "" && cedula !== original && !validarCedulaJS(cedula)) {
            evento.preventDefault();
            alert("Cédula inválida " + cedula);
        }
    });
});
