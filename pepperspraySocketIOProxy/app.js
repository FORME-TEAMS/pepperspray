'use strict';

var ADDRESS = process.env.PEPPERSPRAY_SERVER_ADDRESS || "127.0.0.1";
var PORT = Number(process.env.PEPPERSPRAY_CHAT_PORT || 8081);
var HTTP_ADDRESS = process.env.PEPPERSPRAY_PROXY_BIND_ADDRESS || "127.0.0.1";
var HTTP_PORT = Number(process.env.PEPPERSPRAY_PROXY_PORT || 3002);

const { createLogger, format, transports } = require("winston");
const net = require('net');
const http = require('http');
const socketIo = require('socket.io');

const logger = createLogger({
	level: "info",
	format: format.combine(
		format.timestamp({
			format: "YYYY-MM-DD HH:mm:ss"
		}),
		format.errors({ stack: true }),
		format.splat(),
		format.json()
	),

	transports: [
		new transports.File({ filename: "app.log" })
	]
});

if (process.env.NODE_ENV !== 'production') {
	logger.add(new transports.Console({
		format: format.combine(
			format.colorize(),
			format.simple()
		)
	}));
}

var httpServer = http.Server();
var socketServer = socketIo(httpServer);
socketServer.on("connection", socket => {
	var address = socket.handshake.address;

	logger.info("socket.io connected", { at: address });
	var client = new net.Socket();
	client.connect(PORT, ADDRESS, () => {
		logger.info("client connected", { for: address });
		client.write(JSON.stringify(["addr", address]));
	});

	client.on("close", function () {
		logger.info("client closed");
		socket.disconnect();
	});

	socket.on("disconnect", () => {
		logger.info("socket.io disconnected");
		client.destroy();
	});

	client.on("error", e => {
		logger.warn("client failed: ", { error: e });
		socket.disconnect();
	});

	socket.on("error", e => {
		logger.warn("socket.io failed: ", { error: e });
		client.destroy();
	});

	var proxy = (args) => {
		logger.info("socket.io event forwarded", { event: args[0] });
		client.write(JSON.stringify(Array.from(args)));
	};

	socket.on("login request", (username, password, version) => {
		proxy(["login request", username, password, version]);
	});

	socket.on("retokennect", (token) => {
		proxy(["retokennect", token]);
	});

	var dataBuffer = "";
	client.on("data", data => {
		dataBuffer += data;
		try {
			var emitArgs = JSON.parse(dataBuffer);

			logger.info("client received, sending to socket", { bytes: dataBuffer.length });
			socket.emit.apply(socket, emitArgs);
			dataBuffer = "";
		} catch (error) {
			if (error.name != "SyntaxError") {
				throw error;
			}
		}
	});
});

logger.info("pepperspraySocketIOProxy v1.0.1");
httpServer.listen(HTTP_PORT, HTTP_ADDRESS, () => logger.info("listening on ", { address: HTTP_ADDRESS, port: HTTP_PORT }));
