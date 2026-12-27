package com.renanabade.darksouls.server.live;

import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;
import org.springframework.web.socket.config.annotation.EnableWebSocket;
import org.springframework.web.socket.config.annotation.WebSocketConfigurer;
import org.springframework.web.socket.config.annotation.WebSocketHandlerRegistry;
import org.springframework.web.socket.server.standard.ServletServerContainerFactoryBean;

/**
 * Any origin may connect: no cookie signs anyone in, so another site gains nothing from a visitor's browser. Writing takes the run's key,
 * and watching is public.
 */
@Configuration
@EnableWebSocket
class LiveConfig implements WebSocketConfigurer {
    /** Room for a full message of 100 events. */
    private static final int MAX_MESSAGE = 64 * 1024;

    private final PlayHandler play;
    private final WatchHandler watch;

    LiveConfig(PlayHandler play, WatchHandler watch) {
        this.play = play;
        this.watch = watch;
    }

    @Override
    public void registerWebSocketHandlers(WebSocketHandlerRegistry registry) {
        registry.addHandler(play, "/api/live/play").setAllowedOriginPatterns("*");
        registry.addHandler(watch, "/api/live/watch/*").setAllowedOriginPatterns("*");
    }

    @Bean
    ServletServerContainerFactoryBean webSocketContainer() {
        var container = new ServletServerContainerFactoryBean();
        container.setMaxTextMessageBufferSize(MAX_MESSAGE);
        container.setMaxBinaryMessageBufferSize(1024);
        return container;
    }
}
