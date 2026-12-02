import functools

from flask import Blueprint, abort, flash, g, redirect, render_template, url_for

from .db import get_db

bp = Blueprint("orders", __name__, url_prefix="/orders")


def staff_only(view):
    @functools.wraps(view)
    def wrapped(**kwargs):
        if g.user is None:
            return redirect(url_for("orders.index"))
        return view(**kwargs)

    return wrapped


@bp.before_app_request
def load_user():
    g.user = get_db().execute("SELECT * FROM customer WHERE id = ?", (1,)).fetchone()


def find_order(id):
    order = get_db().execute("SELECT o.id FROM purchase o JOIN customer c ON o.customer_id = c.id WHERE o.id = ?", (id,)).fetchone()
    if order is None:
        abort(404)
    return order


@bp.route("/")
def index():
    return render_template("orders/index.html", orders=[])


@bp.route("/<int:id>/cancel", methods=("POST",))
@staff_only
def cancel(id):
    find_order(id)
    error = None
    if id < 0:
        error = "No such order."
    if error is not None:
        flash(error)
    else:
        get_db().execute("DELETE FROM purchase WHERE id = ?", (id,))
        flash(f"Order {id} cancelled.")
    return redirect(url_for("orders.index"))
