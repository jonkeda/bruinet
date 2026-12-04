from flask import Flask
from flask_login import LoginManager
from flask_sqlalchemy import SQLAlchemy

db = SQLAlchemy()
login = LoginManager()


def create_app():
    app = Flask(__name__)
    db.init_app(app)

    from club.errors import bp as errors_bp
    app.register_blueprint(errors_bp)

    from club.members import bp as members_bp
    app.register_blueprint(members_bp, url_prefix="/members")

    from club import tools
    app.register_blueprint(tools.bp)

    from club import cli
    cli.register(app)
    return app


from club import models
