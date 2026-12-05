$(function () {
    var formulario = $("#formBusqueda");

    if (formulario.length === 0) {
        return;
    }

    var origen = $("#origen");
    var destino = $("#destino");
    var fecha = $("#fecha");
    var boton = $("#btnBuscar");
    var textoBoton = boton.html();
    var fechaInicial = fecha.attr("data-fecha");

    var calendario = flatpickr("#fecha", {
        locale: "es",
        dateFormat: "Y-m-d",
        altInput: true,
        altFormat: "D, j M Y",
        minDate: "today",
        disableMobile: true,
        enable: [function () { return false; }],
        onChange: function () {
            $("#errorFecha").text("");
        }
    });

    function diasDelDestino() {
        var opcion = destino.find("option:selected");

        if (destino.prop("selectedIndex") > 0 && opcion.attr("data-dias")) {
            return opcion.attr("data-dias").split(",");
        }

        return [];
    }

    function aplicarDias() {
        var dias = diasDelDestino();

        calendario.clear();
        calendario.set("enable", [function (dia) {
            return dias.indexOf(String(dia.getDay())) !== -1;
        }]);
    }

    function mostrarDias() {
        var mensaje = $("#mensajeBusqueda");
        var opcion = destino.find("option:selected");

        if (destino.prop("selectedIndex") > 0 && opcion.attr("data-texto")) {
            mensaje.text(opcion.attr("data-texto") + " Solo puedes elegir esos días en el calendario.").removeClass("d-none");
        } else {
            mensaje.addClass("d-none");
        }
    }

    function filtrarDestinos(mantenerSeleccion) {
        var codigo = origen.val();
        var hayDestinos = false;
        var primera = destino.find("option").first();

        destino.find("option").each(function (indice) {
            if (indice === 0) {
                return;
            }

            var visible = $(this).attr("data-origen") === codigo;
            $(this).prop("hidden", !visible).prop("disabled", !visible);
            hayDestinos = hayDestinos || visible;
        });

        if (!mantenerSeleccion || destino.find("option:selected").prop("disabled")) {
            destino.prop("selectedIndex", 0);
        }

        if (codigo === "") {
            primera.text("Seleccione primero el origen");
        } else if (hayDestinos) {
            primera.text("Seleccione");
        } else {
            primera.text("No hay destinos disponibles desde este origen");
        }

        mostrarDias();
        aplicarDias();
    }

    function errorFecha() {
        var valor = fecha.val();

        if (!valor) {
            return "Seleccione una fecha con vuelos.";
        }

        var dias = diasDelDestino();
        var dia = String(new Date(valor + "T00:00:00").getDay());

        if (dias.length > 0 && dias.indexOf(dia) === -1) {
            return "La ruta no opera ese día. Elija uno de los días de operación.";
        }

        return "";
    }

    origen.on("change", function () {
        filtrarDestinos(false);
    });

    destino.on("change", function () {
        mostrarDias();
        aplicarDias();
        $("#errorFecha").text("");
    });

    $("#btnLimpiar").on("click", function () {
        origen.val("");
        $("#pasajeros").val(1);
        filtrarDestinos(false);
        $("#errorOrigen, #errorDestino, #errorFecha, #errorPasajeros").text("");
        $("#advertenciaBusqueda").addClass("d-none");
    });

    formulario.on("submit", function () {
        var pasajeros = Number($("#pasajeros").val());
        var errores = {
            errorOrigen: origen.val() ? "" : "Seleccione el origen.",
            errorDestino: destino.val() ? "" : "Seleccione el destino.",
            errorFecha: errorFecha(),
            errorPasajeros: Number.isInteger(pasajeros) && pasajeros >= 1 && pasajeros <= 7 ? "" : "La cantidad de pasajeros debe estar entre 1 y 7."
        };
        var primerError = "";

        $.each(errores, function (id, texto) {
            $("#" + id).text(texto);

            if (texto && primerError === "") {
                primerError = texto;
            }
        });

        $("#advertenciaBusqueda").toggleClass("d-none", primerError === "");

        if (primerError !== "") {
            if ($("#errorOrigen").length === 0) {
                alert(primerError);
            }

            return false;
        }

        boton.prop("disabled", true).text("Buscando vuelos…");
        return true;
    });

    $(window).on("pageshow", function () {
        boton.prop("disabled", false).html(textoBoton);
    });

    filtrarDestinos(true);

    if (fechaInicial && destino.prop("selectedIndex") > 0) {
        calendario.setDate(fechaInicial);
    }
});
