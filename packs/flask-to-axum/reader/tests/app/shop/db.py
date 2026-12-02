import click
from flask import g


def get_db():
    return g.db


def init_app(app):
    app.cli.add_command(seed_command)


@click.command("seed")
def seed_command():
    get_db().executescript("INSERT INTO customer (name) VALUES ('Ada')")
