$(function () {
    var formulario = $("#formPago");

    if (formulario.length === 0) {
        return;
    }

    function marcaElegida() {
        return $('input[name="marcaTarjeta"]:checked');
    }

    function soloDigitos(texto) {
        return String(texto).replace(/[^0-9]/g, "");
    }

    function formatearNumero() {
        var campo = $("#numeroTarjeta");
        var marca = marcaElegida();
        var longitud = marca.length > 0 ? Number(marca.attr("data-longitud")) : 16;
        var digitos = soloDigitos(campo.val()).substring(0, longitud);

        campo.val(digitos.replace(/(.{4})/g, "$1 ").trim());
    }

    function tarjetaVencida(texto) {
        if (!/^[0-9]{2}\/[0-9]{2}$/.test(texto)) {
            return false;
        }

        var partes = texto.split("/");
        var mes = Number(partes[0]);
        var anio = 2000 + Number(partes[1]);
        var hoy = new Date();

        return anio < hoy.getFullYear() || (anio === hoy.getFullYear() && mes < hoy.getMonth() + 1);
    }

    $('input[name="marcaTarjeta"]').on("change", function () {
        var marca = marcaElegida();
        var longitud = marca.attr("data-longitud");
        var codigo = marca.attr("data-codigo");
        var nombre = marca.attr("data-nombre");

        $("#ayudaNumero").text("Solo números · " + longitud + " dígitos para " + nombre + ".");
        $("#ayudaCodigo").text(codigo + " dígitos para " + nombre + ".");
        $("#codigoSeguridad").attr("maxlength", codigo);
        formatearNumero();
    });

    $("#numeroTarjeta").on("input", formatearNumero);

    $("#codigoSeguridad").on("input", function () {
        $(this).val(soloDigitos($(this).val()));
    });

    $("#vencimiento").on("input", function () {
        var digitos = soloDigitos($(this).val()).substring(0, 4);
        $(this).val(digitos.length > 2 ? digitos.substring(0, 2) + "/" + digitos.substring(2) : digitos);
    });

    formulario.on("submit", function (evento) {
        evento.preventDefault();

        if ($.fn.valid && !formulario.valid()) {
            return;
        }

        var marca = marcaElegida();
        var numero = soloDigitos($("#numeroTarjeta").val());
        var codigo = String($("#codigoSeguridad").val());
        var valido = true;

        $("#errorMarca, #errorNumero, #errorVencimiento, #errorCodigo").text("");

        if (marca.length === 0) {
            $("#errorMarca").text("Elige la marca de la tarjeta.");
            valido = false;
        } else {
            if (numero.length !== Number(marca.attr("data-longitud"))) {
                $("#errorNumero").text("El número debe tener " + marca.attr("data-longitud") + " dígitos para " + marca.attr("data-nombre") + ".");
                valido = false;
            }

            if (codigo.length !== Number(marca.attr("data-codigo"))) {
                $("#errorCodigo").text("El código debe tener " + marca.attr("data-codigo") + " dígitos.");
                valido = false;
            }
        }

        if (tarjetaVencida(String($("#vencimiento").val()))) {
            $("#errorVencimiento").text("La tarjeta está vencida.");
            valido = false;
        }

        if (!valido) {
            return;
        }

        var metodo = $('input[name="metodoPago"]:checked');
        var textoMetodo = metodo.length > 0 ? $('label[for="' + metodo.attr("id") + '"]').text() : "";

        $("#modalMetodo").text(textoMetodo + " · " + marca.attr("data-nombre") + " **** " + numero.slice(-4));
        bootstrap.Modal.getOrCreateInstance(document.getElementById("modalConfirmarPago")).show();
    });

    $("#btnPagarModal").on("click", function () {
        $(this).prop("disabled", true).text("Procesando pago…");
        $("#btnCancelarPago").prop("disabled", true);
        formulario[0].submit();
    });
});
