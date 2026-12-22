"""HTTP adapter for the Backline API."""

import time
from enum import Enum

import httpx

from backline_import.models import ConcertPayload


class Outcome(Enum):
    CREATED = "created"
    ALREADY = "already imported"
    FAILED = "failed"


class AuthError(Exception):
    """The API rejected the token: stop the whole run."""


class BacklineClient:
    """Saves concerts through the API, one at a time. Tests pass a fake transport."""

    def __init__(
        self,
        base_url: str,
        token: str,
        *,
        transport: httpx.BaseTransport | None = None,
        retries: int = 3,
        backoff: float = 0.5,
    ) -> None:
        self.retries = retries
        self.backoff = backoff
        self.client = httpx.Client(
            base_url=base_url,
            headers={"Authorization": f"Bearer {token}"},
            transport=transport,
        )

    def post_concert(self, payload: ConcertPayload) -> tuple[Outcome, str]:
        """POST /v1/concerts. 201 → CREATED; 409 → ALREADY; 400 → FAILED with the
        ProblemDetails errors; 401/403 → raise AuthError; 5xx or network error → retry,
        then FAILED."""
        problem = ""
        for attempt in range(self.retries):
            # Wait before a retry, so there is no wait after the last attempt.
            if attempt > 0:
                time.sleep(self.backoff * 2 ** (attempt - 1))
            try:
                response = self.client.post("/v1/concerts", json=payload.to_json(), timeout=10)
            # Connection errors and timeouts. After a timeout the concert may have been saved
            # anyway. The retry then gets a 409, so it can't be saved twice.
            except httpx.TransportError as err:
                problem = str(err)
                continue

            match response.status_code:
                case 201:
                    return Outcome.CREATED, response.text
                case 409:
                    return Outcome.ALREADY, response.text
                case 400:
                    error_messages = "; ".join(
                        f"{key}: {value}"
                        for key, values in response.json()["errors"].items()
                        for value in values
                    )
                    return Outcome.FAILED, f"{response.status_code}: {error_messages}"
                case 401 | 403:
                    raise AuthError(
                        f"Token rejected ({response.status_code}): "
                        "create one with `dotnet user-jwts create` "
                        "and set BACKLINE_TOKEN."
                    )
                case code if code >= 500:
                    problem = str(response.status_code)
                # Unexpected, such as a 404 from a wrong URL. Fail this concert, not the whole run.
                case _:
                    return Outcome.FAILED, str(response.status_code)
        return (Outcome.FAILED, f"{problem} after {self.retries} attempts")
