from flask import Blueprint

bp = Blueprint("errors", __name__)

from club.errors import handlers
