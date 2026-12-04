from flask import Blueprint

bp = Blueprint("tools", __name__, cli_group=None)


@bp.cli.group()
def cache():
    """Commands on the cache."""


@cache.command()
def clear():
    print("cleared")


@cache.command()
def sync_all():
    print("synced")
