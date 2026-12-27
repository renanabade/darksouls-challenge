package com.renanabade.darksouls.core.run;

/** A message that does not follow the contract. Its text says why, and can be shown to whoever sent it. */
public final class RunMessageException extends RuntimeException {
    public RunMessageException(String message, Throwable cause) {
        super(message, cause);
    }
}
