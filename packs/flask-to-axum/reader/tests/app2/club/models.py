from datetime import datetime
from typing import Optional

import sqlalchemy as sa
import sqlalchemy.orm as so

from club import db, login

team_members = sa.Table(
    "team_members",
    db.metadata,
    sa.Column("member_id", sa.Integer, sa.ForeignKey("member.id"), primary_key=True),
    sa.Column("team_id", sa.Integer, sa.ForeignKey("teams.id"), primary_key=True),
)


class Member(db.Model):
    id: so.Mapped[int] = so.mapped_column(primary_key=True)
    name: so.Mapped[str] = so.mapped_column(sa.String(40), index=True, unique=True)
    about: so.Mapped[Optional[str]] = so.mapped_column(sa.String(140))
    joined: so.Mapped[datetime] = so.mapped_column(default=lambda: datetime.now())

    notes: so.WriteOnlyMapped["MemberNote"] = so.relationship(back_populates="member")
    teams: so.WriteOnlyMapped["Team"] = so.relationship(secondary=team_members, back_populates="members")

    def __repr__(self):
        return "<Member {}>".format(self.name)

    def join(self, team):
        self.teams.add(team)

    @staticmethod
    def find(name):
        return db.session.scalar(sa.select(Member).where(Member.name == name))


class MemberNote(db.Model):
    id: so.Mapped[int] = so.mapped_column(primary_key=True)
    text: so.Mapped[str] = so.mapped_column(sa.String(200))
    member_id: so.Mapped[int] = so.mapped_column(sa.ForeignKey(Member.id), index=True)

    member: so.Mapped[Member] = so.relationship(back_populates="notes")


class Team(db.Model):
    __tablename__ = "teams"

    id = db.Column(db.Integer, primary_key=True)
    title = db.Column(db.String(60), nullable=False, unique=True)
    members = db.relationship("Member", secondary=team_members, back_populates="teams")

    def rename(self, title):
        self.title = title


@login.user_loader
def load_member(id):
    return db.session.get(Member, int(id))
