package com.renanabade.darksouls.core.run;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertInstanceOf;
import static org.junit.jupiter.api.Assertions.assertThrows;
import static org.junit.jupiter.api.Assertions.assertTrue;

import java.nio.file.Path;
import java.time.Instant;
import java.util.ArrayList;
import java.util.List;
import java.util.stream.IntStream;
import java.util.stream.Stream;
import org.junit.jupiter.api.DynamicTest;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.TestFactory;
import tools.jackson.databind.JsonNode;
import tools.jackson.databind.json.JsonMapper;

/** The Java side of contract/run, against the examples every language is tested with. */
class RunContractTest {
    private static final JsonMapper JSON = JsonMapper.builder().build();
    private static final JsonNode EXAMPLES = JSON.readTree(Path.of("../contract/run/examples.json").toFile());
    private static final Instant NOON = Instant.parse("2026-12-24T12:00:00Z");

    private static Stream<DynamicTest> each(String group, java.util.function.Consumer<JsonNode> check) {
        var tests = new ArrayList<DynamicTest>();
        for (var example : EXAMPLES.get(group)) {
            tests.add(DynamicTest.dynamicTest(example.get("name").stringValue(), () -> check.accept(example)));
        }

        assertTrue(!tests.isEmpty(), group);
        return tests.stream();
    }

    @TestFactory
    Stream<DynamicTest> reads_valid_messages_and_writes_them_back() {
        return each("valid", example -> {
            var message = example.get("message");
            assertEquals(message, JSON.readTree(RunJson.write(RunJson.read(message.toString()))));
        });
    }

    @TestFactory
    Stream<DynamicTest> refuses_invalid_messages() {
        return each("invalid", example ->
                assertThrows(RunMessageException.class, () -> RunJson.read(example.get("message").toString())));
    }

    @TestFactory
    Stream<DynamicTest> takes_each_event_once() {
        return each("intake", example -> {
            var sent = numbers(example.get("sent")).stream().map(RunContractTest::event).toList();
            var stored = RunIntake.newEvents(example.get("through").intValue(), sent).stream().map(RunEvent::number).toList();
            assertEquals(numbers(example.get("stored")), stored);
        });
    }

    @Test
    void refuses_what_is_not_a_message() {
        for (var text : List.of("", "null", "[]", "hello", "{\"type\":\"received\",\"through\":1} more")) {
            assertThrows(RunMessageException.class, () -> RunJson.read(text), text);
        }
    }

    @Test
    void says_what_is_wrong() {
        var error = assertThrows(RunMessageException.class, () -> RunJson.read("{\"type\":\"events\",\"events\":[]}"));
        assertEquals("\"events\" is empty", error.getMessage());
    }

    @Test
    void ignores_a_field_it_does_not_know() {
        var message = RunJson.read("{\"type\":\"received\",\"through\":3,\"later\":true}");
        assertEquals(3, assertInstanceOf(RunMessage.Received.class, message).through());
    }

    @Test
    void holds_a_limited_number_of_events() {
        var most = IntStream.rangeClosed(1, RunMessage.MAX_EVENTS).mapToObj(RunContractTest::event).toList();
        assertEquals(RunMessage.MAX_EVENTS, new RunMessage.Events(most).events().size());
        var more = IntStream.rangeClosed(1, RunMessage.MAX_EVENTS + 1).mapToObj(RunContractTest::event).toList();
        assertThrows(IllegalArgumentException.class, () -> new RunMessage.Events(more));
    }

    /** The ids in the examples are real ones, so no one copies a made-up format from them. */
    @Test
    void the_examples_name_what_the_data_set_holds() {
        for (var example : EXAMPLES.get("valid")) {
            for (var event : example.get("message").path("events")) {
                if (event.has("boss")) assertTrue(ids("bosses").contains(event.get("boss").stringValue()));
            }
        }
    }

    private static List<String> ids(String file) {
        var ids = new ArrayList<String>();
        for (var row : JSON.readTree(Path.of("../data/ds1/" + file + ".json").toFile())) ids.add(row.get("id").stringValue());
        return ids;
    }

    private static List<Integer> numbers(JsonNode array) {
        var numbers = new ArrayList<Integer>();
        for (var number : array) numbers.add(number.intValue());
        return numbers;
    }

    private static RunEvent event(int number) {
        return number == 1
                ? new RunEvent.Started(1, NOON, "ds1.8.07-0000000000", RunEvent.Mode.OBSERVE, RunEvent.Source.SIMULATOR)
                : new RunEvent.Death(number, NOON, number);
    }
}
