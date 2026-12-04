from flask import render_template

from club import db
from club.errors import bp


@bp.app_errorhandler(404)
def not_found(error):
    return render_template("errors/404.html"), 404


@bp.app_errorhandler(ValueError)
def bad_value(error):
    db.session.rollback()
    return "Bad value", 400
