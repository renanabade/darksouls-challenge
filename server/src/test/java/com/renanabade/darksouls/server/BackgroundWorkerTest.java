package com.renanabade.darksouls.server;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertTrue;
import static org.junit.jupiter.api.Assertions.fail;

import com.zaxxer.hikari.HikariDataSource;
import java.sql.SQLException;
import java.util.Map;
import java.util.UUID;
import javax.sql.DataSource;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.test.context.TestPropertySource;

/** The one place the worker runs by itself. */
@TestPropertySource(properties = "generation.background=true")
class BackgroundWorkerTest extends ServerTest {
    @Autowired
    private DataSource dataSource;

    @Test
    void the_background_worker_picks_up_what_is_queued() throws InterruptedException {
        var client = client();
        var id = client.post("/api/challenges", Map.of("seed", "in-the-background", "length", "short")).json().get("id").stringValue();
        waitFor(client, id);
    }

    @Test
    void a_job_left_by_another_process_runs_once_its_player_asks_about_it() throws InterruptedException {
        var client = client();
        var done = client.post("/api/challenges", Map.of("seed", "left-behind", "length", "short")).json();
        waitFor(client, done.get("id").stringValue());

        // Queued behind this process's back, as another one would have left it.
        var left = UUID.randomUUID();
        jdbc.update(
                "INSERT INTO generation_jobs (id, code, status, created_at) VALUES (?, ?, 'QUEUED', now())", left, done.get("code").stringValue());
        waitFor(client, left.toString());
    }

    @Test
    void the_pool_lets_go_of_the_database_when_nobody_plays() throws SQLException {
        var pool = dataSource.unwrap(HikariDataSource.class);
        assertEquals(0, pool.getMinimumIdle());
        assertTrue(pool.getIdleTimeout() < pool.getKeepaliveTime(), "an idle connection would be kept alive before it is closed");
    }

    private static void waitFor(Client client, String id) throws InterruptedException {
        for (var i = 0; i < 300; i++) {
            var status = client.get("/api/jobs/" + id).json().get("status").stringValue();
            if (!status.equals("queued")) {
                assertEquals("done", status);
                return;
            }

            Thread.sleep(100);
        }

        fail("the job never finished");
    }
}
