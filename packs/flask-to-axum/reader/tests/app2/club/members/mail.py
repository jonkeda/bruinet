from club.mail import send


def send_welcome(member):
    send(member.name, "Welcome")
