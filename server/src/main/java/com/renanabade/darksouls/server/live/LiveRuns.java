package com.renanabade.darksouls.server.live;

import com.renanabade.darksouls.core.World;
import com.renanabade.darksouls.core.generation.ChallengeCode;
import com.renanabade.darksouls.core.run.RunEvent;
import com.renanabade.darksouls.core.run.RunIntake;
import com.renanabade.darksouls.core.run.RunJson;
import com.renanabade.darksouls.core.run.RunMessage;
import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.security.NoSuchAlgorithmException;
import java.time.Instant;
import java.time.ZoneOffset;
import java.util.List;
import java.util.Locale;
import java.util.UUID;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Repository;
import org.springframework.transaction.annotation.Transactional;
import tools.jackson.databind.json.JsonMapper;

/** The events of the runs being played, each stored once. */
@Repository
public class LiveRuns {
    /** Far more than a run has: it only keeps one client from filling the database. */
    static final int MAX_EVENTS = 20_000;

    private static final JsonMapper JSON = JsonMapper.builder().build();

    private final JdbcClient jdbc;
    private final World world;

    private record Row(byte[] keyHash, int through, boolean ended) {}

    public LiveRuns(JdbcClient jdbc, World world) {
        this.jdbc = jdbc;
        this.world = world;
    }

    /** The last number held of a run; 0 when it has not begun. */
    int through(UUID run, String key) {
        var row = jdbc.sql("SELECT key_hash, through, ended FROM live_runs WHERE id = :id").param("id", run).query(Row.class).optional();
        row.ifPresent(found -> checkKey(found, key));
        return row.map(Row::through).orElse(0);
    }

    /** Stores what is new and returns the last number held. All of it or nothing. */
    @Transactional
    int append(UUID run, String key, List<RunEvent> events) {
        if (events.getFirst() instanceof RunEvent.Started started) begin(run, key, started);

        // The lock makes two connections of one run take turns.
        var row = jdbc.sql("SELECT key_hash, through, ended FROM live_runs WHERE id = :id FOR UPDATE").param("id", run).query(Row.class).optional().orElse(null);
        if (row == null) return 0;
        checkKey(row, key);
        var fresh = RunIntake.newEvents(row.through(), events);
        if (fresh.isEmpty()) return row.through();
        if (row.ended()) throw new RunRefusedException("this run has ended");

        for (var i = 0; i < fresh.size(); i++) {
            check(fresh.get(i), i == fresh.size() - 1);
        }

        jdbc.sql("INSERT INTO live_events (run_id, number, event) SELECT :run, (e ->> 'number')::integer, e FROM jsonb_array_elements(:events::jsonb) e")
                .param("run", run)
                .param("events", JSON.readTree(RunJson.write(new RunMessage.Events(fresh))).get("events").toString())
                .update();
        var through = fresh.getLast().number();
        jdbc.sql("UPDATE live_runs SET through = :through, ended = :ended, updated_at = :now WHERE id = :id")
                .param("through", through)
                .param("ended", fresh.getLast() instanceof RunEvent.Ended)
                .param("now", Instant.now().atOffset(ZoneOffset.UTC))
                .param("id", run)
                .update();
        return through;
    }

    /** A message with the events after a number, or null when there are none. */
    String after(UUID run, int number) {
        return jdbc.sql("""
                        SELECT jsonb_build_object('type', 'events', 'events', jsonb_agg(event ORDER BY number))::text
                        FROM (
                            SELECT number, event FROM live_events WHERE run_id = :run AND number > :number ORDER BY number LIMIT :limit
                        ) next
                        HAVING COUNT(*) > 0
                        """)
                .param("run", run)
                .param("number", number)
                .param("limit", RunMessage.MAX_EVENTS)
                .query(String.class)
                .optional()
                .orElse(null);
    }

    private void begin(UUID run, String key, RunEvent.Started started) {
        var reading = ChallengeCode.decode(world, started.code());
        if (!reading.ok()) throw new RunRefusedException(reading.problem());
        jdbc.sql("""
                        INSERT INTO live_runs (id, key_hash, code, source, through, ended, created_at, updated_at)
                        VALUES (:id, :keyHash, :code, :source, 0, false, :now, :now)
                        ON CONFLICT (id) DO NOTHING
                        """)
                .param("id", run)
                .param("keyHash", hash(key))
                .param("code", started.code())
                .param("source", started.source().name().toLowerCase(Locale.ROOT))
                .param("now", Instant.now().atOffset(ZoneOffset.UTC))
                .update();
    }

    private void check(RunEvent event, boolean last) {
        if (event.number() > MAX_EVENTS) throw new RunRefusedException("a run has at most " + MAX_EVENTS + " events");
        if (event instanceof RunEvent.Ended && !last) throw new RunRefusedException("\"ended\" must be the last event");
        var boss = switch (event) {
            case RunEvent.FightStarted(var number, var at, var id) -> id;
            case RunEvent.FightLost(var number, var at, var id) -> id;
            case RunEvent.FightEscaped(var number, var at, var id) -> id;
            case RunEvent.BossDefeated(var number, var at, var id) -> id;
            default -> null;
        };
        if (boss != null && !world.bosses().containsKey(boss)) throw new RunRefusedException("no such boss: \"" + boss + "\"");
    }

    private static void checkKey(Row row, String key) {
        if (!MessageDigest.isEqual(row.keyHash(), hash(key))) throw new RunRefusedException("this is not the run's key");
    }

    /** Fast on purpose: the key is random and long, so there is nothing to guess. */
    private static byte[] hash(String key) {
        try {
            return MessageDigest.getInstance("SHA-256").digest(key.getBytes(StandardCharsets.UTF_8));
        } catch (NoSuchAlgorithmException impossible) {
            throw new IllegalStateException(impossible);
        }
    }
}
