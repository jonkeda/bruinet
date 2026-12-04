from flask import Blueprint

bp = Blueprint("members", __name__)

from club.members import routes
