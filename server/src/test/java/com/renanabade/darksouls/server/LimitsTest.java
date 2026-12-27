package com.renanabade.darksouls.server;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertTrue;

import org.junit.jupiter.api.Test;

/** What a client can judge by itself, read from a challenge's code. */
class LimitsTest extends ServerTest {
    @Test
    void tells_the_deaths_and_attempts_a_challenge_allows() {
        // The challenge of the README: 7 deaths, 3 attempts against Pinwheel, 2 against Priscilla and 1 against Ceaseless Discharge.
        var limits = client().get("/api/live/limits/ds1.8.07-001GJ00006").json();

        assertEquals("ds1.8.07-001GJ00006", limits.get("code").stringValue());
        assertEquals(18, limits.get("rules").intValue());
        assertEquals(7, limits.get("deaths").intValue());
        assertEquals("{\"ceaseless-discharge\":1,\"crossbreed-priscilla\":2,\"pinwheel\":3}", limits.get("attempts").toString());
    }

    @Test
    void refuses_what_is_no_code_of_this_generator() {
        var answer = client().get("/api/live/limits/nonsense");

        assertEquals(400, answer.status());
        assertTrue(answer.json().get("errors").has("code"), answer.body());
    }
}
