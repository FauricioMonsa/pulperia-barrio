$(function () {
    const connectionStatus = $("#estado-conexion-signalr");
    const unavailableMessage = "Agency temporarily unavailable. Our system is optimizing connection. Retrying soon.";

    function setConnectionStatus(connected, message) {
        connectionStatus.toggleClass("signalr-connected", connected);
        connectionStatus.find(".signalr-status-text").text(message);
    }

    function updateBranchState(sucursalId, estado) {
        const rows = $("[data-sucursal-id='" + sucursalId + "']");
        const recuperada = rows.toArray().some(function (element) {
            return $(element).attr("data-estado") !== "CERRADO";
        });
        const detalle = $("#detalle-sucursal");
        const detalleCoincide = detalle.length &&
            String(detalle.attr("data-sucursal-id")) === String(sucursalId);
        const estadoAnteriorDetalle = detalleCoincide ? detalle.attr("data-estado") : null;

        rows.each(function () {
            const row = $(this);
            row.attr("data-estado", estado);
            row.toggleClass("sucursal-fuera-linea", estado !== "CERRADO");

            const badge = row.find(".badge-circuito");
            if (badge.length) {
                badge.text(estado);
            }

            const message = row.find(".mensaje-sucursal-fuera-linea");
            if (message.length) {
                message.text(unavailableMessage).toggle(estado !== "CERRADO");
            }

            if (row.find(".existencia-disponible").length) {
                row.find(".existencia-disponible, .existencia-reservada").each(function () {
                    const cell = $(this);
                    if (estado !== "CERRADO") {
                        cell.empty();
                    }
                });
            }
        });

        if (detalleCoincide) {
            detalle.attr("data-estado", estado);
            if (estado !== "CERRADO") {
                detalle.html(
                    '<div class="sucursal-fuera-linea aviso-sucursal-fuera-linea" role="status">' +
                    unavailableMessage +
                    "</div>");
            } else if (estadoAnteriorDetalle !== "CERRADO") {
                $.get(detalle.data("contenido-url"))
                    .done(function (html) {
                        if (detalle.attr("data-estado") === "CERRADO") {
                            detalle.html(html);
                        }
                    })
                    .fail(function () {
                        if (detalle.attr("data-estado") === "CERRADO") {
                            detalle.text("No se pudo actualizar el detalle de la sucursal.");
                        }
                    });
            }
        }

        if (estado === "CERRADO" && recuperada) {
            const sucursalBody = $("#filas-sucursales");
            if (sucursalBody.length) {
                $.get(sucursalBody.data("contenido-url"))
                    .done(function (html) {
                        sucursalBody.html(html);
                    })
                    .fail(function () {
                        console.error("No se pudo actualizar la consulta de sucursales.");
                    });
            }

            const articulos = $("#articulos-contenido");
            if (articulos.length) {
                const url = new URL(articulos.data("contenido-url"), window.location.origin);
                const busqueda = $("#busqueda").val();
                if (busqueda) {
                    url.searchParams.set("busqueda", busqueda);
                }
                $.get(url.toString())
                    .done(function (html) {
                        articulos.html(html);
                    })
                    .fail(function () {
                        console.error("No se pudo actualizar el inventario de artículos.");
                    });
            }
        }
    }

    function cargarEstados() {
        $.getJSON("/Simulacion/Estados")
            .done(function (estados) {
                estados.forEach(function (item) {
                    updateBranchState(item.sucursalId, item.estado);
                });
            })
            .fail(function () {
                console.error("No se pudieron cargar los estados de las sucursales.");
            });
    }

    $("#filas-simulacion").on("click", ".boton-simulacion", function () {
        const button = $(this);
        const row = button.closest("tr");
        const simularCaida = button.attr("data-simular") === "true";
        const token = button.closest("form").find("input[name='__RequestVerificationToken']").val();
        $("#error-simulacion").addClass("d-none").text("");

        $.ajax({
            url: "/Simulacion/CambiarSimulacion",
            method: "POST",
            data: {
                sucursalId: row.data("sucursal-id"),
                simularCaida: simularCaida,
                __RequestVerificationToken: token
            }
        }).done(function (result) {
            button.attr("data-simular", String(!result.simularCaida));
            button.text(result.simularCaida ? "Restablecer" : "Simular caída");
        }).fail(function () {
            $("#error-simulacion")
                .removeClass("d-none")
                .text("No se pudo actualizar la simulación. Intenta de nuevo.");
        });
    });

    $("#detalle-sucursal").on("click", ".producto-sucursal-row", function () {
        const row = $(this);
        const detalle = $("#detalle-sucursal");
        const reservas = $("#reservas-producto");
        const productoId = row.data("producto-id");
        if (detalle.attr("data-estado") !== "CERRADO" || !reservas.length) {
            return;
        }

        row.addClass("producto-sucursal-seleccionado")
            .siblings(".producto-sucursal-row")
            .removeClass("producto-sucursal-seleccionado");
        reservas.attr("data-producto-seleccionado", productoId)
            .html('<p class="text-secondary">Cargando reservas...</p>');

        $.get(reservas.data("url"), {
            sucursalId: detalle.data("sucursal-id"),
            productoId: productoId
        }).done(function (html) {
            if (detalle.attr("data-estado") === "CERRADO" &&
                String(reservas.attr("data-producto-seleccionado")) === String(productoId)) {
                reservas.html(html);
            }
        }).fail(function (request) {
            if (detalle.attr("data-estado") === "CERRADO" &&
                String(reservas.attr("data-producto-seleccionado")) === String(productoId)) {
                reservas.text(request.status === 404
                    ? "No se encontró el producto seleccionado."
                    : "No se pudieron cargar las reservas. Intenta de nuevo.");
            }
        });
    });

    $("#detalle-sucursal").on("keydown", ".producto-sucursal-row", function (event) {
        if (event.key === "Enter" || event.key === " ") {
            event.preventDefault();
            $(this).trigger("click");
        }
    });

    const connection = new signalR.HubConnectionBuilder()
        .withUrl("/hubs/sucursales")
        .withAutomaticReconnect([0, 2000, 10000, 30000])
        .build();

    connection.on("EstadoSucursalCambiado", updateBranchState);
    connection.onreconnecting(function () {
        setConnectionStatus(false, "Reconectando...");
    });
    connection.onreconnected(function () {
        setConnectionStatus(true, "Conectado");
        cargarEstados();
    });
    connection.onclose(function () {
        setConnectionStatus(false, "Desconectado");
        conectar();
    });

    function conectar() {
        connection.start()
            .then(function () {
                setConnectionStatus(true, "Conectado");
                cargarEstados();
            })
            .catch(function () {
                setConnectionStatus(false, "Desconectado");
                window.setTimeout(conectar, 5000);
            });
    }

    conectar();
});
