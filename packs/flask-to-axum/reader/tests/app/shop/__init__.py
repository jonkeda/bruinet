from flask import Flask


def create_app():
    app = Flask(__name__)

    @app.route("/ping")
    def ping():
        return "pong"

    from . import db
    from . import orders

    db.init_app(app)
    app.register_blueprint(orders.bp)
    app.add_url_rule("/", endpoint="index")
    app.config.update(SECRET_KEY="dev")
    return app
