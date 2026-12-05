$(function () {
    function mostrarDescripcionRol() {
        var rol = $("#Input_Rol").val();
        var texto = "";

        if (rol === "Cliente") {
            texto = "Busca, reserva y compra pasajes, y ve los boletos comprados a su nombre.";
        } else if (rol === "Pasajero") {
            texto = "Solo ve sus boletos y hace su check-in con su cédula.";
        }

        $("#descripcionRol").text(texto);
    }

    if ($("#Input_Rol").length > 0) {
        $("#Input_Rol").on("change", mostrarDescripcionRol);
        mostrarDescripcionRol();
    }

    $("#chkVerContrasena").on("click", function () {
        var tipo = this.checked ? "text" : "password";
        $("#Input_Password, #Input_ConfirmPassword").attr("type", tipo);
    });

    var reglasContrasena = {
        longitud: function (valor) { return valor.length >= 8; },
        mayuscula: function (valor) { return /\p{Lu}/u.test(valor); },
        minuscula: function (valor) { return /\p{Ll}/u.test(valor); },
        numero: function (valor) { return /[0-9]/.test(valor); },
        simbolo: function (valor) { return /[^\p{L}\p{N}]/u.test(valor); }
    };

    if ($("#requisitosContrasena").length > 0) {
        $("#Input_Password").on("input", function () {
            var valor = $(this).val();

            $("#requisitosContrasena li").each(function () {
                var item = $(this);
                var cumple = reglasContrasena[item.attr("data-regla")](valor);

                item.toggleClass("cumple", cumple);
                item.find("i").attr("class", cumple ? "bi bi-check-circle-fill" : "bi bi-circle");
            });
        });
    }

    $(".form-con-cedula").on("submit", function (evento) {
        var cedula = String($("#Input_PhoneNumber").val());

        if (!validarCedulaJS(cedula)) {
            evento.preventDefault();
            alert("Cédula inválida " + cedula);
        }
    });

    $("#account").on("submit", function () {
        if (typeof $(this).valid !== "function" || $(this).valid()) {
            $("#login-submit").prop("disabled", true).text("Verificando…");
        }
    });
});
