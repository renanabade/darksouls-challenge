package com.renanabade.darksouls.server;

import static org.junit.jupiter.api.Assertions.assertEquals;

import com.renanabade.darksouls.core.run.RunJson;
import com.renanabade.darksouls.core.run.RunMessage;
import java.net.URI;
import java.net.http.HttpClient;
import java.net.http.WebSocket;
import java.util.UUID;
import java.util.concurrent.BlockingQueue;
import java.util.concurrent.CompletionStage;
import java.util.concurrent.LinkedBlockingQueue;
import java.util.concurrent.TimeUnit;
import org.junit.jupiter.api.Test;
import org.springframework.test.context.TestPropertySource;

/** What a page hears while nothing happens, with the waits cut short. */
@TestPropertySource(properties = {"live.heartbeat=200ms", "live.quiet=1s"})
class QuietRunTest extends ServerTest {
    @Test
    void a_watcher_hears_from_the_server_and_is_let_go_when_nothing_happens() throws InterruptedException {
        BlockingQueue<String> received = new LinkedBlockingQueue<>();
        var listener = new WebSocket.Listener() {
            @Override
            public CompletionStage<?> onText(WebSocket socket, CharSequence data, boolean last) {
                received.add(data.toString());
                socket.request(1);
                return null;
            }

            @Override
            public CompletionStage<?> onClose(WebSocket socket, int status, String reason) {
                received.add("closed " + status);
                return null;
            }
        };
        try (var http = HttpClient.newHttpClient()) {
            var address = URI.create("ws://localhost:" + port + "/api/live/watch/" + UUID.randomUUID());
            http.newWebSocketBuilder().buildAsync(address, listener).join();

            assertEquals(new RunMessage.Received(0), RunJson.read(received.poll(10, TimeUnit.SECONDS)));
            String last;
            do last = received.poll(10, TimeUnit.SECONDS);
            while (last != null && !last.startsWith("closed"));
            assertEquals("closed 4000", last);
        }
    }
}
