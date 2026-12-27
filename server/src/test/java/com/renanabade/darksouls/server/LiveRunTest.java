package com.renanabade.darksouls.server;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertNotNull;
import static org.junit.jupiter.api.Assertions.assertTrue;

import com.renanabade.darksouls.core.World;
import com.renanabade.darksouls.core.generation.ChallengeCode;
import com.renanabade.darksouls.core.generation.GeneratorConfig;
import com.renanabade.darksouls.core.generation.Length;
import com.renanabade.darksouls.core.orders.Difficulty;
import com.renanabade.darksouls.core.run.RunEvent;
import com.renanabade.darksouls.core.run.RunJson;
import com.renanabade.darksouls.core.run.RunMessage;
import java.net.URI;
import java.net.http.HttpClient;
import java.net.http.WebSocket;
import java.nio.file.Files;
import java.nio.file.Path;
import java.time.Instant;
import java.util.ArrayList;
import java.util.List;
import java.util.UUID;
import java.util.concurrent.BlockingQueue;
import java.util.concurrent.CompletionStage;
import java.util.concurrent.LinkedBlockingQueue;
import java.util.concurrent.TimeUnit;
import java.util.stream.IntStream;
import org.junit.jupiter.api.AfterEach;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.condition.EnabledIfEnvironmentVariable;
import org.junit.jupiter.api.io.TempDir;
import org.springframework.beans.factory.annotation.Autowired;

/** A live run over real WebSockets: one that plays and others that watch. */
class LiveRunTest extends ServerTest {
    private static final Instant NOON = Instant.parse("2026-12-24T12:00:00Z");
    private static final String KEY = "a-key-for-the-tests-and-nothing-else";
    private static final String CLOSED = "closed";

    private final HttpClient http = HttpClient.newHttpClient();
    private final List<Socket> sockets = new ArrayList<>();
    private final UUID run = UUID.randomUUID();

    @Autowired
    private World world;

    @AfterEach
    void closeSockets() {
        sockets.forEach(socket -> socket.socket.abort());
    }

    private final class Socket implements WebSocket.Listener {
        private final BlockingQueue<String> received = new LinkedBlockingQueue<>();
        private final StringBuilder part = new StringBuilder();
        private final WebSocket socket;

        Socket(String path) {
            socket = http.newWebSocketBuilder().buildAsync(URI.create("ws://localhost:" + port + path), this).join();
            sockets.add(this);
        }

        @Override
        public CompletionStage<?> onText(WebSocket from, CharSequence data, boolean last) {
            part.append(data);
            if (last) {
                received.add(part.toString());
                part.setLength(0);
            }

            from.request(1);
            return null;
        }

        @Override
        public CompletionStage<?> onClose(WebSocket from, int status, String reason) {
            received.add(CLOSED);
            return null;
        }

        String next() {
            try {
                var text = received.poll(10, TimeUnit.SECONDS);
                assertNotNull(text, "nothing came");
                return text;
            } catch (InterruptedException error) {
                throw new IllegalStateException(error);
            }
        }

        Socket send(RunMessage message) {
            return send(RunJson.write(message));
        }

        Socket send(String text) {
            socket.sendText(text, true).join();
            return this;
        }

        void refused(String why) {
            var refused = (RunMessage.Refused) RunJson.read(next());
            assertTrue(refused.reason().contains(why), refused.reason());
            assertEquals(CLOSED, next());
        }

        void received(int through) {
            assertEquals(new RunMessage.Received(through), RunJson.read(next()));
        }

        /** The numbers of the next events, however many messages they come in. */
        List<Integer> numbers(int count) {
            var numbers = new ArrayList<Integer>();
            while (numbers.size() < count) {
                ((RunMessage.Events) RunJson.read(next())).events().forEach(event -> numbers.add(event.number()));
            }

            return numbers;
        }
    }

    private Socket play(String key, int through) {
        var socket = new Socket("/api/live/play").send(new RunMessage.Hello(RunMessage.VERSION, run, key));
        socket.received(through);
        return socket;
    }

    private Socket watch() {
        return new Socket("/api/live/watch/" + run);
    }

    private RunEvent event(int number) {
        var code = ChallengeCode.encode(world, new GeneratorConfig("live", Difficulty.EASY, Length.SHORT));
        return number == 1
                ? new RunEvent.Started(1, NOON, code, RunEvent.Mode.OBSERVE, RunEvent.Source.SIMULATOR)
                : new RunEvent.Death(number, NOON, number - 1);
    }

    private RunMessage events(int from, int to) {
        return new RunMessage.Events(IntStream.rangeClosed(from, to).mapToObj(this::event).toList());
    }

    private static List<Integer> range(int from, int to) {
        return IntStream.rangeClosed(from, to).boxed().toList();
    }

    private int stored() {
        return jdbc.queryForObject("SELECT COUNT(*) FROM live_events WHERE run_id = ?", Integer.class, run);
    }

    @Test
    void a_run_goes_on_after_the_connection_drops_and_nothing_counts_twice() {
        var first = play(KEY, 0).send(events(1, 3));
        first.received(3);
        first.socket.abort();

        var second = play(KEY, 3);
        second.send(events(2, 5)).received(5);
        second.send(events(2, 5)).received(5);
        second.send(events(8, 9)).received(5);
        assertEquals(5, stored());
    }

    @Test
    void whoever_watches_gets_what_was_and_then_what_comes_in_order() {
        var early = watch();
        var player = play(KEY, 0);
        player.send(events(1, 100)).received(100);
        player.send(events(101, 150)).received(150);
        var late = watch();
        assertEquals(range(1, 150), late.numbers(150));
        for (var number = 151; number <= 170; number++) player.send(events(number, number)).received(number);
        assertEquals(range(151, 170), late.numbers(20));
        assertEquals(range(1, 170), early.numbers(170));
    }

    @Test
    void what_is_watched_is_what_was_sent_and_never_the_key() {
        play(KEY, 0).send(events(1, 2)).received(2);
        var text = watch().next();
        assertEquals(events(1, 2), RunJson.read(text));
        assertTrue(!text.contains(KEY));
    }

    @Test
    void only_the_key_writes() {
        play(KEY, 0).send(events(1, 1)).received(1);
        new Socket("/api/live/play").send(new RunMessage.Hello(1, run, KEY + "-not")).refused("key");
    }

    @Test
    void two_that_begin_the_same_run_do_not_share_it() {
        var one = play(KEY, 0);
        var other = play(KEY + "-not", 0);
        one.send(events(1, 1)).received(1);
        other.send(events(1, 2)).refused("key");
        assertEquals(1, stored());
    }

    @Test
    void nothing_comes_after_the_end() {
        var player = play(KEY, 0);
        player.send(events(1, 1)).received(1);
        var end = new RunMessage.Events(List.of(new RunEvent.Ended(2, NOON, RunEvent.Outcome.FAILED)));
        player.send(end).received(2);
        player.send(end).received(2);
        player.send(events(3, 3)).refused("ended");
        assertEquals(2, stored());
    }

    @Test
    void a_refused_message_stores_none_of_its_events() {
        var unknown = new RunMessage.Events(List.of(event(1), new RunEvent.BossDefeated(2, NOON, "nobody")));
        play(KEY, 0).send(unknown).refused("nobody");
        assertEquals(0, stored());
        assertEquals(0, jdbc.queryForObject("SELECT COUNT(*) FROM live_runs WHERE id = ?", Integer.class, run));
        play(KEY, 0).send(new RunMessage.Events(List.of(new RunEvent.Ended(2, NOON, RunEvent.Outcome.FAILED), event(3)))).received(0);
    }

    @Test
    void refuses_what_is_out_of_place() {
        new Socket("/api/live/play").send(events(1, 1)).refused("hello");
        new Socket("/api/live/play").send(new RunMessage.Hello(99, run, KEY)).refused("version");
        new Socket("/api/live/play").send("nonsense").refused("not a run message");
        play(KEY, 0).send(new RunMessage.Received(3)).refused("only the server");
        var code = new RunEvent.Started(1, NOON, "not-a-code", RunEvent.Mode.OBSERVE, RunEvent.Source.GAME);
        play(KEY, 0).send(new RunMessage.Events(List.of(code))).refused("");
        assertEquals(CLOSED, new Socket("/api/live/watch/mine").next());
        assertEquals(CLOSED, watch().send("hello").next());
    }

    @Test
    void a_full_message_fits() {
        play(KEY, 0).send(events(1, RunMessage.MAX_EVENTS)).received(RunMessage.MAX_EVENTS);
    }

    @Test
    void names_the_bosses_and_the_areas_of_each_map() {
        var names = client().get("/api/live/names").json();
        assertEquals("Taurus Demon", names.get("bosses").get("taurus-demon").stringValue());
        assertEquals("[\"Undead Burg\",\"Undead Parish\"]", names.get("maps").get("m10_01").toString());
    }

    @Test
    void a_live_run_is_not_on_the_ranking() {
        var before = client().get("/api/ranking").json().get("total").intValue();
        play(KEY, 0).send(events(1, 2)).received(2);
        assertEquals(before, client().get("/api/ranking").json().get("total").intValue());
    }

    /** The real client playing its made-up game, when TEST_CLIENT holds the path of its program. Windows only, so not in CI. */
    @Test
    @EnabledIfEnvironmentVariable(named = "TEST_CLIENT", matches = ".+")
    void the_real_client_sends_a_whole_run(@TempDir Path folder) throws Exception {
        var code = ((RunEvent.Started) event(1)).code();
        var client = new ProcessBuilder(System.getenv("TEST_CLIENT"), "--simulate", "1", "--deaths", "0", "--code", code,
                        "--runs", folder.toString(), "--server", "ws://localhost:" + port)
                .redirectErrorStream(true)
                .redirectOutput(folder.resolve("output.txt").toFile())
                .start();
        try {
            assertTrue(client.waitFor(90, TimeUnit.SECONDS), "the client did not finish");
        } finally {
            client.destroyForcibly();
        }

        var output = Files.readString(folder.resolve("output.txt"));
        assertEquals(0, client.exitValue(), output);
        try (var files = Files.list(folder)) {
            var name = files.map(file -> file.getFileName().toString()).filter(file -> file.endsWith(".jsonl")).findFirst().orElseThrow();
            var events = ((RunMessage.Events) RunJson.read(new Socket("/api/live/watch/" + name.replace(".jsonl", "")).next())).events();
            assertEquals(RunEvent.Source.SIMULATOR, ((RunEvent.Started) events.getFirst()).source());
            assertEquals(RunEvent.Outcome.FAILED, ((RunEvent.Ended) events.getLast()).outcome());
            assertEquals(1, events.stream().filter(RunEvent.Death.class::isInstance).count());
        }
    }
}
