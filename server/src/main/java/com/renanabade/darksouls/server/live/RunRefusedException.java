package com.renanabade.darksouls.server.live;

/** What a client sent will not be taken, now or later. Its text is for whoever sent it. */
class RunRefusedException extends RuntimeException {
    RunRefusedException(String message) {
        super(message);
    }
}
