import os

from flask import flash, g, redirect, render_template, url_for
from flask_babel import _

from club import db
from club.members import bp
from club.members.forms import EmptyForm, JoinForm, LeaveForm
from club.members.mail import send_welcome
from club.members.models import Basket
from club.models import Member, Team, team_members


@bp.before_app_request
def remember_visit():
    g.visits = 1


@bp.route("/", methods=["GET", "POST"])
@bp.route("/list", methods=["GET", "POST"])
def index():
    return render_template("members/index.html", members=db.session.scalars(db.select(Member)))


@bp.route("/join", methods=["GET", "POST"])
def join():
    form = JoinForm()
    if form.validate_on_submit():
        member = Member(name=form.name.data)
        db.session.add(member)
        send_welcome(member)
        flash(_("Welcome, %(name)s!", name=member.name))
        return redirect(url_for("members.index"))
    return render_template("members/join.html", form=form)


@bp.route("/leave/<int:id>", methods=["POST"])
def leave(id):
    form = LeaveForm()
    if form.validate_on_submit():
        db.session.execute(team_members.delete().where(team_members.c.member_id == id))
    return redirect(url_for("members.index"))


@bp.route("/teams/<int:id>/add/<name>", methods=["POST"])
def add_to_team(id, name):
    member = Member.find(name)
    member.join(db.session.get(Team, id))
    label = ", ".join([name, "added"])
    os.path.join("exports", label)
    member.rename(label)
    return redirect(url_for("members.index"))


@bp.route("/quit", methods=["GET", "POST"])
def quit():
    form = LeaveForm()
    return render_template("members/quit.html", form=form)


@bp.route("/first")
def first():
    return render_template("members/either.html", form=JoinForm())


@bp.route("/second")
def second():
    form = EmptyForm()
    return render_template("members/either.html", form=form)


@bp.route("/both")
def both():
    return render_template("members/both.html", form=JoinForm(), other=EmptyForm())


@bp.route("/lib")
def lib():
    form = LeaveForm()
    return render_template("members/lib.html", form=form, member=Member.find("Ada"))


@bp.route("/labels")
def labels():
    return os.path.join("exports", ", ".join(["a", "b"]))


@bp.route("/basket/<int:id>", methods=["POST"])
def fill(id):
    names = []
    names.append("x")
    kept = db.session.get(Basket, id)
    db.session.add(kept)
    basket = Basket()
    basket.add(names)
    return str(basket.count())


def refill(basket):
    basket.append(1)
