import click


def register(app):
    @app.cli.group()
    def roster():
        """Commands on the roster."""

    @roster.command()
    @click.argument("team")
    @click.option("--all", is_flag=True)
    def export(team, all):
        print(team)

    @roster.command("wipe")
    def wipe_roster():
        print("gone")
