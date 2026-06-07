FROM postgres:18.4

RUN apt-get update && apt-get install -y \
    curl \
    cron \
    gzip \
    python3 \
    pipx \
    && rm -rf /var/lib/apt/lists/*

# install aws cli
RUN pipx install awscli

ENV PATH="/root/.local/bin:$PATH"

# check if file ends with newline, if not add it, because cron requires it

COPY backup.sh /backup.sh
COPY backup-cron /etc/cron.d/backup-cron

RUN echo "" >> /etc/cron.d/backup-cron

RUN chmod +x /backup.sh
RUN chmod 0644 /etc/cron.d/backup-cron

# install cron job
RUN crontab /etc/cron.d/backup-cron

# 🔥 IMPORTANT: ensure cron uses full PATH
RUN echo "PATH=/root/.local/bin:/usr/local/sbin:/usr/local/bin:/usr/sbin:/usr/bin:/sbin:/bin" >> /etc/environment

CMD ["cron", "-f"]