"""The payload the tool sends to the Backline API."""

import datetime
from dataclasses import dataclass


@dataclass(frozen=True)
class ConcertPayload:
    row: int  # sheet row number (header = 1)
    title: str
    date: datetime.date
    venue: str
    city: str | None
    promoter: str | None
    rating: int
    notes: str | None
    artists: tuple[str, ...]  # billing order, headliner first

    def to_json(self) -> dict[str, object]:
        """Exactly the API's ConcertRequest: camelCase keys, ISO date, no `row`."""
        return {
            "title": self.title,
            "date": self.date.isoformat(),
            "venue": self.venue,
            "city": self.city,
            "promoter": self.promoter,
            "rating": self.rating,
            "notes": self.notes,
            "artists": list(self.artists),
        }
