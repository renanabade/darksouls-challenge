package com.renanabade.darksouls.core.run;

import tools.jackson.core.JacksonException;
import tools.jackson.databind.DeserializationFeature;
import tools.jackson.databind.MapperFeature;
import tools.jackson.databind.json.JsonMapper;

/** Run messages as JSON. Strict on what the contract names, and deaf to fields it does not, which a newer client may send. */
public final class RunJson {
    private static final JsonMapper MAPPER = JsonMapper.builder()
            .disable(MapperFeature.ALLOW_COERCION_OF_SCALARS)
            .disable(DeserializationFeature.ACCEPT_FLOAT_AS_INT)
            .disable(DeserializationFeature.FAIL_ON_UNKNOWN_PROPERTIES)
            .enable(DeserializationFeature.FAIL_ON_MISSING_CREATOR_PROPERTIES)
            .build();

    private RunJson() {}

    public static String write(RunMessage message) {
        return MAPPER.writerFor(RunMessage.class).writeValueAsString(message);
    }

    public static RunMessage read(String json) {
        RunMessage message;
        try {
            message = MAPPER.readValue(json, RunMessage.class);
        } catch (JacksonException error) {
            var ours = error.getCause() instanceof IllegalArgumentException cause ? cause.getMessage() : null;
            throw new RunMessageException(ours != null ? ours : "this is not a run message", error);
        }

        if (message == null) throw new RunMessageException("this is not a run message", null);
        return message;
    }
}
